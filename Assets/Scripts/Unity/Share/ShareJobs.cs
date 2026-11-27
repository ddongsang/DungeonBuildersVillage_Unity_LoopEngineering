using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace DBV.Unity
{
    /// <summary>
    /// 작업 실행기 (docs/specs/_archive/m6-2-share-ui.md §4.4). 계약: work는 워커(또는 실행기가 정한 곳)에서, onDone은 반드시 메인 스레드에서
    /// 정확히 한 번 호출한다. 실구현은 ThreadPoolJobRunner.
    /// </summary>
    public interface IJobRunner
    {
        void Run<T>(Func<T> work, Action<T> onDone);
    }

    /// <summary>시험용: 같은 스레드에서 즉시 실행한다.</summary>
    public sealed class ImmediateJobRunner : IJobRunner
    {
        public void Run<T>(Func<T> work, Action<T> onDone)
        {
            onDone(work());
        }
    }

    /// <summary>시험용: 실행을 쌓아 두었다가 시험이 완료 시점을 정한다.</summary>
    public sealed class ManualJobRunner : IJobRunner
    {
        private readonly Queue<Action> _pending = new Queue<Action>();

        public int PendingCount
        {
            get { return _pending.Count; }
        }

        public void Run<T>(Func<T> work, Action<T> onDone)
        {
            _pending.Enqueue(() => onDone(work()));
        }

        /// <summary>쌓인 작업 하나를 실행하고 완료 콜백까지 부른다. 없으면 false.</summary>
        public bool RunNext()
        {
            if (_pending.Count == 0)
            {
                return false;
            }

            _pending.Dequeue()();
            return true;
        }
    }

    /// <summary>
    /// 실제 실행기: 작업은 스레드 풀에서, 완료 콜백은 Pump를 부른 스레드(메인)에서 호출한다. 부트스트랩이 Update에서 Pump를 부른다.
    /// </summary>
    public sealed class ThreadPoolJobRunner : IJobRunner
    {
        private readonly ConcurrentQueue<Action> _done = new ConcurrentQueue<Action>();

        public void Run<T>(Func<T> work, Action<T> onDone)
        {
            Task.Run(() =>
            {
                T result;
                try
                {
                    result = work();
                }
                catch (Exception)
                {
                    // 호출 쪽(ShareJobs)이 이미 예외를 막지만, 콜백이 반드시 한 번 불리도록 방어한다.
                    result = default(T);
                }

                _done.Enqueue(() => onDone(result));
            });
        }

        /// <summary>끝난 작업의 완료 콜백을 모두 부른다(메인 스레드에서). 부른 개수를 돌려준다.</summary>
        public int Pump()
        {
            int count = 0;
            Action action;
            while (_done.TryDequeue(out action))
            {
                action();
                count++;
            }

            return count;
        }
    }

    /// <summary>
    /// 한 번에 하나만 실행하는 공유 작업 관리자. 저장소를 건드리는 작업이 겹치지 않게 Busy 동안 새 요청을 거부한다.
    /// Cancel은 결과 콜백만 막는다(워커는 기존 시간 한도에서 끝나므로 그때까지 Busy가 유지된다).
    /// </summary>
    public sealed class ShareJobs
    {
        private readonly IJobRunner _runner;
        private int _generation;

        public ShareJobs(IJobRunner runner)
        {
            _runner = runner;
        }

        public bool Busy { get; private set; }

        /// <summary>
        /// 작업을 시작한다. 이미 실행 중이면 false. work에서 예외가 나면 fault()의 값이 결과가 된다.
        /// done은 취소되지 않았을 때만 메인 스레드에서 한 번 불린다.
        /// </summary>
        public bool TryStart<T>(Func<T> work, Func<T> fault, Action<T> done)
        {
            if (Busy)
            {
                return false;
            }

            Busy = true;
            int generation = _generation;
            _runner.Run(
                () =>
                {
                    try
                    {
                        return work();
                    }
                    catch (Exception)
                    {
                        return fault();
                    }
                },
                result =>
                {
                    Busy = false;
                    if (generation == _generation && done != null)
                    {
                        done(result);
                    }
                });
            return true;
        }

        /// <summary>진행 중인 작업의 결과를 버린다(마을을 떠날 때).</summary>
        public void Cancel()
        {
            _generation++;
        }
    }
}
