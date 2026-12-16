using System;
using System.Collections.Generic;
using DBV.Core.Common;
using DBV.Core.Dungeon;
using DBV.Core.Dungeon.Edit;
using DBV.Core.Economy;
using DBV.Core.Village;
using CoreResources = DBV.Core.Economy.Resources;

namespace DBV.Unity
{
    /// <summary>마을을 읽은 결과(docs/specs/_archive/village-economy.md §4.4).</summary>
    public enum VillageLoadOutcome
    {
        /// <summary>저장 파일을 그대로 이어서 쓴다.</summary>
        Loaded,

        /// <summary>파일이 없어 새 마을을 만들고 저장했다.</summary>
        Created,

        /// <summary>파일이 손상돼 옆으로 옮기고 새 마을로 시작했다.</summary>
        Recovered,

        /// <summary>파일을 읽거나 옮기지 못했다. 원본을 지키려고 이번 실행에서는 저장하지 않는다.</summary>
        SaveDisabled
    }

    /// <summary>내 던전 목록 한 줄에 보여 줄 값(docs/specs/_archive/dungeon-operation.md §4.7).</summary>
    public struct MyDungeon
    {
        public string Key;
        public OperationState State;
        public CoreResources UpkeepPerHour;
        public CoreResources IncomePerHour;
        public TimeSpan DormantDuration;

        /// <summary>저장본을 읽었는가. 못 읽었으면 요율이 0이고 재개와 탐험을 막는다.</summary>
        public bool Readable;
    }

    /// <summary>
    /// 원장 + VillageModel + 던전 운영 + 저장소 묶음. 규칙은 Core가 갖고, 이 클래스는 읽기/쓰기와 정산 시점만 정한다
    /// (상태가 바뀌면 바로 저장). 씬마다 새로 Load한다(씬 사이 정적 상태 없음).
    /// 던전 운영(docs/specs/_archive/dungeon-operation.md §4)은 던전 저장소를 준 경우에만 한다. 주지 않으면 파일의 운영 상태를 그대로 보존한다.
    /// </summary>
    public sealed class VillageGame
    {
        private readonly IVillageStore _store;
        private readonly bool _saveDisabled;

        private IDungeonStorage _dungeons;
        private DungeonOperations _operations;

        /// <summary>던전 저장소 없이 읽은 경우, 파일의 운영 상태(저장할 때 그대로 다시 쓴다).</summary>
        private List<KeyValuePair<string, OperationSnapshot>> _untouched = new List<KeyValuePair<string, OperationSnapshot>>();

        /// <summary>저장본을 읽지 못한 던전. 상태와 순서는 지키되 요율 0으로 두고 재개는 막는다 [임시].</summary>
        private readonly HashSet<string> _unreadable = new HashSet<string>(StringComparer.Ordinal);

        private readonly Dictionary<string, DungeonCostResult> _rates = new Dictionary<string, DungeonCostResult>(StringComparer.Ordinal);

        /// <summary>원장과 모델이 쓰는 시계. 에디터도 같은 시계로 원장을 다룬다(명세 §4.6).</summary>
        public IClock Clock { get; }

        public Ledger Ledger { get; }
        public VillageModel Model { get; }
        public VillageLoadOutcome Outcome { get; }

        /// <summary>손상 파일을 옮긴 이름(Recovered일 때만).</summary>
        public string AsideName { get; }

        /// <summary>읽기 오류(Recovered일 때의 원인). 그 밖에는 None.</summary>
        public VillageSaveError ReadError { get; }

        /// <summary>마지막 저장이 실패했으면 true(저장이 꺼진 상태 포함).</summary>
        public bool LastSaveFailed { get; private set; }

        /// <summary>운영 중인 던전(우선순위 순서 포함). 던전 저장소 없이 읽었으면 null. 바꾸는 것은 이 클래스를 통해서만 한다.</summary>
        public DungeonOperations Operations
        {
            get { return _operations; }
        }

        private VillageGame(IVillageStore store, IClock clock, Ledger ledger, VillageModel model, VillageLoadOutcome outcome,
            string asideName, VillageSaveError readError)
        {
            _store = store;
            Clock = clock;
            Ledger = ledger;
            Model = model;
            Outcome = outcome;
            AsideName = asideName;
            ReadError = readError;
            _saveDisabled = outcome == VillageLoadOutcome.SaveDisabled;
            LastSaveFailed = _saveDisabled;
        }

        /// <param name="dungeons">던전 저장소. 주면 저장한(Saved) 던전을 모두 운영하고 읽은 직후 한 번 정산한다.</param>
        public static VillageGame Load(IVillageStore store, IClock clock, IDungeonStorage dungeons = null, BuildTimeTable buildTimes = null)
        {
            string text;
            StoreRead read = store.TryRead(out text);
            if (read == StoreRead.Failed)
            {
                return New(store, clock, dungeons, VillageLoadOutcome.SaveDisabled, null, VillageSaveError.None, buildTimes);
            }

            if (read == StoreRead.Missing)
            {
                return New(store, clock, dungeons, VillageLoadOutcome.Created, null, VillageSaveError.None, buildTimes);
            }

            CoreResources balances;
            VillageSnapshot snapshot;
            List<KeyValuePair<string, OperationSnapshot>> operations;
            VillageSaveError error = VillageSave.TryRead(text, out balances, out snapshot, out operations);
            if (error == VillageSaveError.None)
            {
                var ledger = new Ledger(clock, balances);
                var game = new VillageGame(store, clock, ledger, VillageModel.Restore(ledger, clock, snapshot, buildTimes), VillageLoadOutcome.Loaded, null,
                    VillageSaveError.None);
                if (game.StartDungeons(dungeons, operations))
                {
                    game.Save();
                }

                return game;
            }

            string aside = store.MoveAside(clock.UtcNow);
            if (aside == null)
            {
                return New(store, clock, dungeons, VillageLoadOutcome.SaveDisabled, null, error, buildTimes);
            }

            return New(store, clock, dungeons, VillageLoadOutcome.Recovered, aside, error, buildTimes);
        }

        private static VillageGame New(IVillageStore store, IClock clock, IDungeonStorage dungeons, VillageLoadOutcome outcome, string aside,
            VillageSaveError error, BuildTimeTable buildTimes)
        {
            var ledger = new Ledger(clock, EconomyTable.StartBalances);
            var game = new VillageGame(store, clock, ledger, new VillageModel(ledger, clock, buildTimes), outcome, aside, error);
            game.StartDungeons(dungeons, new List<KeyValuePair<string, OperationSnapshot>>());
            if (outcome != VillageLoadOutcome.SaveDisabled)
            {
                game.Save();
            }

            return game;
        }

        public CoreResources Balances
        {
            get { return Ledger.Balances; }
        }

        public CoreResources Pending()
        {
            return Model.PendingProduction();
        }

        /// <summary>수령한 뒤 던전을 정산한다. 받은 것이 있거나 정산했으면 저장한다. 돌려주는 값은 수령량이다.</summary>
        public CoreResources Collect()
        {
            CoreResources got = Model.Collect();
            bool settled = SettleDue();
            if (!got.IsZero || settled)
            {
                Save();
            }

            return got;
        }

        /// <summary>
        /// 밀린 유지비를 먼저 정산하고 건설/업그레이드를 시작한다(Core가 먼저 수령한다). 상태가 바뀌면 저장한다.
        /// </summary>
        public bool TryStartBuild(BuildingType type)
        {
            bool settled = SettleDue();
            bool done = Model.TryStartBuild(type);
            if (done || settled)
            {
                Save();
            }

            return done;
        }

        /// <summary>
        /// 완료 대기인 건물을 완료한다(docs/specs/_archive/village-build-time.md §4.5b): 수령(이전 레벨 기준) 후 레벨 +1, 그다음 던전 정산.
        /// 완료 대기가 아니면 false이고 collected는 0.
        /// </summary>
        public bool CompleteBuild(BuildingType type, out CoreResources collected)
        {
            bool done = Model.TryCompleteBuild(type, out collected);
            bool settled = SettleDue();
            if (done || settled)
            {
                Save();
            }

            return done;
        }

        /// <summary>
        /// 정산할 시간(완전한 1시간)이 찬 던전이 있으면 정산한 뒤 저장하고 true. 없으면 아무 일도 없다.
        /// </summary>
        public bool SettleDungeons()
        {
            if (!SettleDue())
            {
                return false;
            }

            Save();
            return true;
        }

        /// <summary>우선순위 순서(앞이 먼저)의 운영 중인 던전 목록. 운영하지 않으면 빈 목록.</summary>
        public List<MyDungeon> ListDungeons()
        {
            var list = new List<MyDungeon>();
            if (_operations == null)
            {
                return list;
            }

            foreach (string key in _operations.Order)
            {
                DungeonOperation op = _operations.Get(key);
                DungeonCostResult cost = _rates[key];
                list.Add(new MyDungeon
                {
                    Key = key,
                    State = op.State,
                    UpkeepPerHour = cost.UpkeepPerHour,
                    IncomePerHour = cost.IncomePerHour,
                    DormantDuration = op.DormantDuration(),
                    Readable = !_unreadable.Contains(key)
                });
            }

            return list;
        }

        public int DormantCount()
        {
            int count = 0;
            if (_operations != null)
            {
                foreach (string key in _operations.Order)
                {
                    if (_operations.Get(key).State == OperationState.Dormant)
                    {
                        count++;
                    }
                }
            }

            return count;
        }

        /// <summary>탐험할 수 있는가: 운영 중이고(휴면 아님) 저장본을 읽을 수 있다.</summary>
        public bool CanExploreDungeon(string key)
        {
            DungeonOperation op = _operations != null ? _operations.Get(key) : null;
            return op != null && op.State == OperationState.Active && !_unreadable.Contains(key);
        }

        /// <summary>우선순위를 한 칸 옮기고 저장한다. 지난 시간은 옮기기 전 순서로 먼저 정산한다. 옮길 수 없으면 false.</summary>
        public bool MoveDungeon(string key, bool up)
        {
            if (_operations == null)
            {
                return false;
            }

            bool settled = SettleDue();
            bool moved = up ? _operations.MoveUp(key) : _operations.MoveDown(key);
            if (moved || settled)
            {
                Save();
            }

            return moved;
        }

        /// <summary>휴면 던전을 1시간분 유지비를 내고 재개한다. 모자라거나 저장본을 읽지 못한 던전이면 false.</summary>
        public bool TryResumeDungeon(string key)
        {
            if (_operations == null)
            {
                return false;
            }

            bool settled = SettleDue();
            DungeonOperation op = _operations.Get(key);
            bool resumed = op != null && !_unreadable.Contains(key) && op.State == OperationState.Dormant && op.Resume();
            if (resumed || settled)
            {
                Save();
            }

            return resumed;
        }

        /// <summary>
        /// 던전 저장에 성공한 직후 부른다: 새 던전은 지금부터 우선순위 맨 뒤에서 운영하고, 있던 던전은 요율만 바꾼다(휴면은 그대로).
        /// 그 전에 SettleDungeons를 불러 지난 시간을 이전 요율로 정산해 둔다. 파일에 쓰는 것은 부르는 쪽의 Save다.
        /// </summary>
        public void ApplySavedDungeon(string key)
        {
            if (_operations == null || !StorageKey.IsValid(key))
            {
                return;
            }

            DungeonCostResult cost = Rates(key);
            if (!_operations.SetRates(key, cost.UpkeepPerHour, cost.IncomePerHour))
            {
                _operations.Add(key, cost.UpkeepPerHour, cost.IncomePerHour);
            }
        }

        /// <summary>
        /// 지금 상태를 쓴다. 원장 잔액이 밖(에디터 저장 등)에서 바뀐 뒤에도 부른다.
        /// 마지막 정산 시각도 바뀔 수 있으므로 수령 안 한 시간도 그대로 이어진다.
        /// </summary>
        public bool Save()
        {
            if (_saveDisabled)
            {
                LastSaveFailed = true;
                return false;
            }

            List<KeyValuePair<string, OperationSnapshot>> operations = _operations != null ? _operations.Snapshot() : _untouched;
            LastSaveFailed = !_store.TryWrite(VillageSave.Write(Ledger.Balances, Model.Snapshot(), operations));
            return !LastSaveFailed;
        }

        /// <summary>
        /// 파일의 운영 상태와 저장한 던전을 맞추고 한 번 정산한다(§4.6). 파일에만 있는 항목은 버리고, 저장본에만 있는 던전은
        /// 지금부터 키 순서로 맨 뒤에 붙인다. 파일에 다시 써야 하면 true.
        /// </summary>
        private bool StartDungeons(IDungeonStorage dungeons, List<KeyValuePair<string, OperationSnapshot>> saved)
        {
            if (dungeons == null)
            {
                _untouched = saved;
                return false;
            }

            _dungeons = dungeons;
            _operations = new DungeonOperations(Ledger, Clock);
            var keys = new List<string>();
            foreach (string key in dungeons.List(StorageKind.Saved))
            {
                if (StorageKey.IsValid(key))
                {
                    keys.Add(key);
                }
            }

            var existing = new HashSet<string>(keys, StringComparer.Ordinal);
            bool changed = false;
            foreach (KeyValuePair<string, OperationSnapshot> entry in saved)
            {
                if (!existing.Contains(entry.Key))
                {
                    changed = true;
                    continue;
                }

                DungeonCostResult cost = Rates(entry.Key);
                _operations.Add(entry.Key, cost.UpkeepPerHour, cost.IncomePerHour, entry.Value);
            }

            foreach (string key in keys)
            {
                if (_operations.Contains(key))
                {
                    continue;
                }

                DungeonCostResult cost = Rates(key);
                _operations.Add(key, cost.UpkeepPerHour, cost.IncomePerHour);
                changed = true;
            }

            return SettleDue() || changed;
        }

        /// <summary>
        /// 모든 던전을 한 시간씩 우선순위대로 정산한다(§4.2). 유지비는 지갑에 있는 자원으로만 내고 마을 생산물은 수령하지 않는다.
        /// 정산할 시간이 없으면 아무 일도 없고 false.
        /// </summary>
        private bool SettleDue()
        {
            if (!HasDueHour())
            {
                return false;
            }

            _operations.SettleAll();
            return true;
        }

        private bool HasDueHour()
        {
            if (_operations == null)
            {
                return false;
            }

            DateTime now = Clock.UtcNow;
            foreach (string key in _operations.Order)
            {
                DungeonOperation op = _operations.Get(key);
                if (op.State == OperationState.Active && now - op.LastSettle >= TimeSpan.FromHours(1))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>요율은 저장본의 던전 데이터에서 계산한다. 읽지 못하면 0이고 _unreadable에 넣는다.</summary>
        private DungeonCostResult Rates(string key)
        {
            string json;
            string proofJson;
            if (_dungeons.TryRead(StorageKind.Saved, key, out json, out proofJson))
            {
                DungeonLoadResult loaded = DungeonLoader.Load(json);
                if (loaded.Success)
                {
                    try
                    {
                        DungeonCostResult cost = DungeonCosts.Calculate(loaded.Data);
                        _unreadable.Remove(key);
                        _rates[key] = cost;
                        return cost;
                    }
                    catch (ArgumentException)
                    {
                        // 비용이 정의되지 않은 요소: 읽지 못한 것으로 친다.
                    }
                }
            }

            _unreadable.Add(key);
            var none = new DungeonCostResult(CoreResources.Zero, CoreResources.Zero, CoreResources.Zero);
            _rates[key] = none;
            return none;
        }
    }
}
