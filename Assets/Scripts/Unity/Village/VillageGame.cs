using DBV.Core.Common;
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

    /// <summary>
    /// 원장 + VillageModel + 저장소 묶음. 규칙은 Core가 갖고, 이 클래스는 읽기/쓰기 시점만 정한다(상태가 바뀌면 바로 저장).
    /// 씬마다 새로 Load한다(씬 사이 정적 상태 없음).
    /// </summary>
    public sealed class VillageGame
    {
        private readonly IVillageStore _store;
        private readonly bool _saveDisabled;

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

        public static VillageGame Load(IVillageStore store, IClock clock)
        {
            string text;
            StoreRead read = store.TryRead(out text);
            if (read == StoreRead.Failed)
            {
                return New(store, clock, VillageLoadOutcome.SaveDisabled, null, VillageSaveError.None);
            }

            if (read == StoreRead.Missing)
            {
                VillageGame created = New(store, clock, VillageLoadOutcome.Created, null, VillageSaveError.None);
                created.Save();
                return created;
            }

            CoreResources balances;
            VillageSnapshot snapshot;
            VillageSaveError error = VillageSave.TryRead(text, out balances, out snapshot);
            if (error == VillageSaveError.None)
            {
                var ledger = new Ledger(clock, balances);
                return new VillageGame(store, clock, ledger, VillageModel.Restore(ledger, clock, snapshot), VillageLoadOutcome.Loaded, null,
                    VillageSaveError.None);
            }

            string aside = store.MoveAside(clock.UtcNow);
            if (aside == null)
            {
                return New(store, clock, VillageLoadOutcome.SaveDisabled, null, error);
            }

            VillageGame recovered = New(store, clock, VillageLoadOutcome.Recovered, aside, error);
            recovered.Save();
            return recovered;
        }

        private static VillageGame New(IVillageStore store, IClock clock, VillageLoadOutcome outcome, string aside, VillageSaveError error)
        {
            var ledger = new Ledger(clock, EconomyTable.StartBalances);
            return new VillageGame(store, clock, ledger, new VillageModel(ledger, clock), outcome, aside, error);
        }

        public CoreResources Balances
        {
            get { return Ledger.Balances; }
        }

        public CoreResources Pending()
        {
            return Model.PendingProduction();
        }

        /// <summary>수령한다. 받은 것이 있으면 저장한다.</summary>
        public CoreResources Collect()
        {
            CoreResources got = Model.Collect();
            if (!got.IsZero)
            {
                Save();
            }

            return got;
        }

        /// <summary>건설/업그레이드(Core가 먼저 수령한다). 성공하면 저장한다.</summary>
        public bool TryLevelUp(BuildingType type)
        {
            if (!Model.TryLevelUp(type))
            {
                return false;
            }

            Save();
            return true;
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

            LastSaveFailed = !_store.TryWrite(VillageSave.Write(Ledger.Balances, Model.Snapshot()));
            return !LastSaveFailed;
        }
    }
}
