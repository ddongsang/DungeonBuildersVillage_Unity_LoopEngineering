using System;
using System.Collections.Generic;
using DBV.Core.Dungeon.Solver;

namespace DBV.Core.Dungeon.Play
{
    /// <summary>
    /// 칸 단위 행동 목록(솔버 경로, 증명)을 자유 이동 입력으로 바꾼다 (docs/specs/_archive/combat-and-look.md §5 조건 2).
    /// 지금 행동의 방향을 누르고 있다가 세션 기록이 늘면 다음 행동으로 넘어간다. 시험과 재생 시연이 쓴다.
    /// </summary>
    public sealed class PathFollower
    {
        private readonly DungeonSession _session;
        private readonly IList<PlayAction> _path;
        private int _index;
        private int _seen;

        public PathFollower(DungeonSession session, IList<PlayAction> path)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            if (path == null)
            {
                throw new ArgumentNullException("path");
            }

            _session = session;
            _path = path;
            _seen = session.History.Count;
        }

        public bool Done
        {
            get
            {
                Sync();
                return _index >= _path.Count;
            }
        }

        public int Index
        {
            get
            {
                Sync();
                return _index;
            }
        }

        /// <summary>이번 틱의 입력. interact가 true면 이동 대신 상호작용(F)을 한다.</summary>
        public void Next(out int inputX, out int inputY, out bool interact)
        {
            inputX = 0;
            inputY = 0;
            interact = false;
            Sync();
            if (_index >= _path.Count)
            {
                return;
            }

            PlayAction a = _path[_index];
            switch (a)
            {
                case PlayAction.Up: inputY = -1; break;
                case PlayAction.Down: inputY = 1; break;
                case PlayAction.Right: inputX = 1; break;
                case PlayAction.Left: inputX = -1; break;
                default: interact = true; break;
            }
        }

        private void Sync()
        {
            int now = _session.History.Count;
            if (now > _seen)
            {
                _index += now - _seen;
                _seen = now;
            }
            else if (now < _seen)
            {
                _index = 0;
                _seen = now;
            }
        }
    }
}
