using System;
using System.Collections.Generic;
using DBV.Core.Common;
using DBV.Core.Economy;

namespace DBV.Core.Dungeon
{
    /// <summary>
    /// 여러 던전의 운영(docs/specs/multi-dungeon-economy.md §4.1). 던전은 키로 구분하고 우선순위 순서(앞이 먼저)를 가진다.
    /// 정산은 시각 순서로 한 시간씩, 같은 시각이면 우선순위 순서로 번갈아 처리한다.
    /// 그래서 한 원장을 나눠 쓰는 던전 하나가 자기 24시간을 한꺼번에 가져가 뒤 던전을 굶기지 못한다.
    /// 못 내는 던전은 그 시간부터 휴면에 들고, 나머지는 계속 처리한다.
    /// </summary>
    public sealed class DungeonOperations
    {
        private readonly ILedger _ledger;
        private readonly IClock _clock;
        private readonly Dictionary<string, DungeonOperation> _byKey = new Dictionary<string, DungeonOperation>(StringComparer.Ordinal);
        private readonly List<string> _order = new List<string>();

        public DungeonOperations(ILedger ledger, IClock clock)
        {
            if (ledger == null) throw new ArgumentNullException(nameof(ledger));
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            _ledger = ledger;
            _clock = clock;
        }

        public int Count => _order.Count;

        /// <summary>우선순위 순서의 키 목록(앞이 먼저).</summary>
        public IReadOnlyList<string> Order => _order;

        public bool Contains(string key)
        {
            return key != null && _byKey.ContainsKey(key);
        }

        /// <summary>없으면 null.</summary>
        public DungeonOperation Get(string key)
        {
            DungeonOperation op;
            return key != null && _byKey.TryGetValue(key, out op) ? op : null;
        }

        /// <summary>던전을 우선순위 맨 뒤에 더한다. 운영은 지금(lastSettle = 지금)부터 시작한다.</summary>
        public DungeonOperation Add(string key, Resources upkeepPerHour, Resources incomePerHour)
        {
            CheckNewKey(key);
            return Append(key, new DungeonOperation(_ledger, _clock, upkeepPerHour, incomePerHour));
        }

        /// <summary>저장한 상태의 던전을 우선순위 맨 뒤에 더한다(저장한 순서대로 부르면 순서가 복원된다).</summary>
        public DungeonOperation Add(string key, Resources upkeepPerHour, Resources incomePerHour, OperationSnapshot snapshot)
        {
            CheckNewKey(key);
            return Append(key, DungeonOperation.Restore(_ledger, _clock, upkeepPerHour, incomePerHour, snapshot));
        }

        private void CheckNewKey(string key)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("key must not be empty", nameof(key));
            if (_byKey.ContainsKey(key)) throw new ArgumentException("duplicate key: " + key, nameof(key));
        }

        private DungeonOperation Append(string key, DungeonOperation op)
        {
            _byKey.Add(key, op);
            _order.Add(key);
            return op;
        }

        /// <summary>우선순위를 한 칸 올린다. 없는 키이거나 이미 맨 앞이면 false.</summary>
        public bool MoveUp(string key)
        {
            return Move(key, -1);
        }

        /// <summary>우선순위를 한 칸 내린다. 없는 키이거나 이미 맨 뒤면 false.</summary>
        public bool MoveDown(string key)
        {
            return Move(key, 1);
        }

        private bool Move(string key, int delta)
        {
            int from = key == null ? -1 : _order.IndexOf(key);
            int to = from + delta;
            if (from < 0 || to < 0 || to >= _order.Count) return false;
            _order[from] = _order[to];
            _order[to] = key;
            return true;
        }

        /// <summary>우선순위 순서의 (키, 상태) 목록. 마을 저장 파일에 그대로 쓴다.</summary>
        public List<KeyValuePair<string, OperationSnapshot>> Snapshot()
        {
            var list = new List<KeyValuePair<string, OperationSnapshot>>(_order.Count);
            foreach (string key in _order)
            {
                list.Add(new KeyValuePair<string, OperationSnapshot>(key, _byKey[key].Snapshot()));
            }

            return list;
        }

        public bool Remove(string key)
        {
            if (key == null || !_byKey.Remove(key)) return false;
            _order.Remove(key);
            return true;
        }

        /// <summary>휴면 던전을 1시간분 유지비를 내고 재개한다. 없는 키는 false.</summary>
        public bool Resume(string key)
        {
            DungeonOperation op = Get(key);
            return op != null && op.Resume();
        }

        /// <summary>정산이 끝난 직후에만 부른다(정산 중인 시간이 남아 있으면 InvalidOperationException). 없는 키는 false.</summary>
        public bool SetRates(string key, Resources upkeepPerHour, Resources incomePerHour)
        {
            DungeonOperation op = Get(key);
            if (op == null) return false;
            op.SetRates(upkeepPerHour, incomePerHour);
            return true;
        }

        /// <summary>경과한 시간을 모두 정산한다(던전별 상한 24시간, 초과분 버림).</summary>
        public void SettleAll()
        {
            while (true)
            {
                DungeonOperation next = null;
                DateTime nextTime = default(DateTime);
                for (int i = 0; i < _order.Count; i++)
                {
                    DungeonOperation op = _byKey[_order[i]];
                    DateTime t;
                    if (!op.TryPeekHour(out t)) continue;
                    // 같은 시각이면 먼저 나온(우선순위가 높은) 것이 이긴다(엄격한 부등호).
                    if (next == null || t < nextTime)
                    {
                        next = op;
                        nextTime = t;
                    }
                }

                if (next == null) return;
                next.TrySettleHour();
            }
        }
    }
}
