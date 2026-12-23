using System;
using System.Collections.Generic;
using DBV.Core.Dungeon.Solver;

namespace DBV.Core.Dungeon.Play
{
    public enum MotionEventType
    {
        /// <summary>플레이어의 칸이 바뀌었다(경계를 넘음, 블록을 밀고 들어감, 링크로 옮겨짐). Move에 칸 규칙의 결과가 있다.</summary>
        Arrived
    }

    public sealed class MotionEvent
    {
        public MotionEventType Type;
        public MoveDirection Direction;
        public MoveResult Move;
    }

    /// <summary>
    /// 자유 이동 (docs/specs/_archive/combat-and-look.md §4.1). 8방향 실시간 이동을 칸 규칙 호출로 바꾸는 정수 틱 상태기계.
    /// 좌표는 현재 방 기준 고정소수점(1칸 = PlayTuning.CellUnits, 칸 (x, y)는 [x*1000, x*1000+999]).
    /// 플레이어의 칸은 DungeonSession.Position이고, 중심이 옆 칸으로 넘어가는 순간 TryMove를 한 번 부른다.
    /// 몸(정사각형, 반지름 PlayerRadius)은 X축과 Y축을 따로 움직이고 앞쪽 가장자리가 새 칸에 들어갈 때만 막힘을 본다.
    /// float, 시간, 난수를 쓰지 않으므로 같은 입력열이면 항상 같은 결과다.
    /// </summary>
    public sealed class PlayerMotion
    {
        private readonly DungeonSession _session;
        private readonly List<MotionEvent> _events = new List<MotionEvent>();
        private int _x;
        private int _y;
        private bool _hasPrev;
        private int _prevX;
        private int _prevY;
        private int _pushTicks;
        private MoveDirection _pushDir;
        private bool _following;
        private MoveDirection _followDir;
        private bool _teleported;

        public PlayerMotion(DungeonSession session)
        {
            if (session == null)
            {
                throw new ArgumentNullException("session");
            }

            _session = session;
            Reset();
        }

        /// <summary>
        /// 칸 규칙 밖에서 막는 칸(현재 방 좌표). 전투 계층이 "보스가 살아 있으면 목표 칸 진입 불가"(§4.3)에 쓴다. null이면 없음.
        /// </summary>
        public Func<int, int, bool> ExtraBlocked;

        /// <summary>
        /// 다른 몸(적)에 막히는가: (fromX, fromY) → (toX, toY) 이동이 막히면 true. 전투 계층이 적과 몸이 겹치거나 뚫고 지나가지 않게 쓴다.
        /// 막히면 이동량을 반씩 줄여 다시 본다. null이면 없음.
        /// </summary>
        public Func<int, int, int, int, bool> BodyBlocked;

        /// <summary>중심 X(현재 방 기준 고정소수점).</summary>
        public int X { get { return _x; } }

        /// <summary>중심 Y(현재 방 기준 고정소수점, 아래가 +).</summary>
        public int Y { get { return _y; } }

        /// <summary>중심이 실제로 있는 칸. 되돌아가는 여유 구간에서는 플레이어의 칸(Session.Position)과 잠깐 다를 수 있다.</summary>
        public int CenterCellX { get { return PlayTuning.CellOf(_x); } }

        public int CenterCellY { get { return PlayTuning.CellOf(_y); } }

        /// <summary>마지막 입력 방향(-1..1). 처음에는 아래(0, 1).</summary>
        public int FacingX { get; private set; }

        public int FacingY { get; private set; }

        /// <summary>마지막 입력 방향의 4방향 근사(가로 성분 우선).</summary>
        public MoveDirection Facing
        {
            get
            {
                if (FacingX > 0) return MoveDirection.Right;
                if (FacingX < 0) return MoveDirection.Left;
                return FacingY < 0 ? MoveDirection.Up : MoveDirection.Down;
            }
        }

        /// <summary>이번 틱에 움직였는가(걷기 동작용).</summary>
        public bool Walking { get; private set; }

        /// <summary>블록을 밀고 그 칸으로 따라 들어가는 중(입력을 받지 않는다).</summary>
        public bool IsFollowing { get { return _following; } }

        /// <summary>블록을 미는 중 누적된 틱(PushDelayTicks에 닿으면 밀린다). 밀고 있지 않으면 0.</summary>
        public int PushTicks { get { return _pushTicks; } }

        /// <summary>세션을 Restart하거나 다시 만든 뒤 부른다. 플레이어의 칸 중심에 선다.</summary>
        public void Reset()
        {
            _x = PlayTuning.CenterOf(_session.X);
            _y = PlayTuning.CenterOf(_session.Y);
            _hasPrev = false;
            _pushTicks = 0;
            _following = false;
            _teleported = false;
            Walking = false;
            FacingX = 0;
            FacingY = 1;
            _events.Clear();
        }

        /// <summary>
        /// 한 틱 진행. 입력은 축마다 -1/0/1(그리드 기준: +x 오른쪽, +y 아래). 반환 목록은 다음 Tick 때 재사용되므로 즉시 읽는다.
        /// </summary>
        public List<MotionEvent> Tick(int inputX, int inputY)
        {
            return Tick(inputX, inputY, 1000);
        }

        /// <summary>
        /// 입력 이동 비율(‰)을 받는 Tick. 1000이면 평소와 같다. 미끄러지는 동안의 접지력에 쓴다(docs/specs/_archive/m6-7-knockback-slide.md §4.2).
        /// </summary>
        public List<MotionEvent> Tick(int inputX, int inputY, int speedPermille)
        {
            _events.Clear();
            Walking = false;
            _teleported = false;
            int ix = Math.Sign(inputX);
            int iy = Math.Sign(inputY);
            if (_following)
            {
                Follow();
                return _events;
            }

            if (ix == 0 && iy == 0)
            {
                _pushTicks = 0;
                return _events;
            }

            FacingX = ix;
            FacingY = iy;
            int speed = (ix != 0 && iy != 0 ? PlayTuning.PlayerSpeed * PlayTuning.DiagonalPermille / 1000 : PlayTuning.PlayerSpeed) * speedPermille / 1000;
            if (speed < 1 && speedPermille > 0)
            {
                speed = 1; // 접지력이 아주 작아도 입력은 조금이라도 먹는다.
            }
            int startX = _x, startY = _y;
            bool blocked = false;
            if (ix != 0)
            {
                blocked |= !MoveAxis(true, ix * speed, false);
            }

            if (iy != 0 && !_teleported)
            {
                blocked |= !MoveAxis(false, iy * speed, false);
            }

            bool pushing = false;
            if (blocked && !_teleported && (ix == 0) != (iy == 0))
            {
                pushing = Assist(ix != 0, ix != 0 ? ix : iy, speed);
            }

            if (!pushing)
            {
                _pushTicks = 0;
            }

            Walking = _x != startX || _y != startY || _following;
            return _events;
        }

        /// <summary>
        /// 밀려남(넉백). 문/폭탄벽/블록/링크 칸에는 들어가지 않고 효과 없이 겹칠 수 있는 칸으로만 밀린다.
        /// 칸이 바뀌면 TryMove가 불리고 이벤트가 직전 Tick의 목록 뒤에 붙는다(같은 틱에 Tick 다음에 부른다).
        /// </summary>
        public void Displace(int dx, int dy)
        {
            if (_following)
            {
                return;
            }

            DisplaceAxis(true, dx);
            DisplaceAxis(false, dy);
        }

        /// <summary>직전 Tick/Displace의 이벤트(다음 Tick 때 비워진다).</summary>
        public List<MotionEvent> Events { get { return _events; } }

        private void DisplaceAxis(bool xAxis, int delta)
        {
            const int Chunk = PlayTuning.HalfCell - 100;
            while (delta != 0)
            {
                int step = Math.Max(-Chunk, Math.Min(Chunk, delta));
                delta -= step;
                if (!MoveAxis(xAxis, step, true))
                {
                    return;
                }
            }
        }

        private static MoveDirection DirOf(bool xAxis, int sign)
        {
            if (xAxis)
            {
                return sign > 0 ? MoveDirection.Right : MoveDirection.Left;
            }

            return sign > 0 ? MoveDirection.Down : MoveDirection.Up;
        }

        /// <summary>한 축으로 움직인다. 막혀서 덜 갔으면 false. |delta| &lt; 1칸.</summary>
        private bool MoveAxis(bool xAxis, int delta, bool passive)
        {
            if (delta == 0)
            {
                return true;
            }

            int r = PlayTuning.PlayerRadius;
            int pos = xAxis ? _x : _y;
            int other = xAxis ? _y : _x;
            int sign = delta > 0 ? 1 : -1;
            int oldLead = pos + sign * r;
            int newLead = oldLead + delta;
            int oldCol = PlayTuning.CellOf(oldLead);
            int newCol = PlayTuning.CellOf(newLead);
            int target = pos + delta;
            bool full = true;
            if (newCol != oldCol)
            {
                int lo = PlayTuning.CellOf(other - r);
                int hi = PlayTuning.CellOf(other + r);
                for (int k = lo; k <= hi; k++)
                {
                    if (Blocked(xAxis ? newCol : k, xAxis ? k : newCol, passive))
                    {
                        full = false;
                        break;
                    }
                }

                if (!full)
                {
                    target = sign > 0 ? newCol * PlayTuning.CellUnits - 1 - r : oldCol * PlayTuning.CellUnits + r;
                }
            }

            if (BodyBlocked != null && target != pos)
            {
                int step = target - pos;
                for (int i = 0; i < 5 && step != 0 && BlockedByBody(xAxis, pos, other, pos + step); i++)
                {
                    step /= 2;
                    full = false;
                }

                if (step != 0 && BlockedByBody(xAxis, pos, other, pos + step))
                {
                    step = 0;
                }

                target = pos + step;
            }

            if (xAxis)
            {
                _x = target;
            }
            else
            {
                _y = target;
            }

            Cross(xAxis, passive);
            return full;
        }

        private bool BlockedByBody(bool xAxis, int pos, int other, int to)
        {
            return xAxis ? BodyBlocked(pos, other, to, other) : BodyBlocked(other, pos, other, to);
        }

        /// <summary>중심이 플레이어의 칸을 벗어났으면 칸 규칙으로 옆 칸에 들어간다(되돌아가는 경우는 여유값을 넘어야 한다).</summary>
        private void Cross(bool xAxis, bool passive)
        {
            int lx = _session.X, ly = _session.Y;
            int c = xAxis ? PlayTuning.CellOf(_x) : PlayTuning.CellOf(_y);
            int l = xAxis ? lx : ly;
            if (c == l)
            {
                return;
            }

            int sign = c > l ? 1 : -1;
            int nx = xAxis ? lx + sign : lx;
            int ny = xAxis ? ly : ly + sign;
            int boundary = sign > 0 ? (l + 1) * PlayTuning.CellUnits : l * PlayTuning.CellUnits;
            int pos = xAxis ? _x : _y;
            int depth = sign > 0 ? pos - boundary : boundary - 1 - pos;
            if (_hasPrev && _prevX == nx && _prevY == ny && depth < PlayTuning.Hysteresis)
            {
                return;
            }

            MoveDirection dir = DirOf(xAxis, sign);
            MoveResult result = Blocked(nx, ny, passive) ? null : _session.TryMove(dir);
            if (result == null || !result.Moved)
            {
                // 겹칠 때는 열렸던 칸이 그새 막혔다(예: 열쇠 하나로 문 둘에 겹침). 중심을 플레이어의 칸 안으로 되돌린다.
                int back = sign > 0 ? boundary - 1 : boundary;
                if (xAxis)
                {
                    _x = back;
                }
                else
                {
                    _y = back;
                }

                return;
            }

            _hasPrev = true;
            _prevX = lx;
            _prevY = ly;
            if (!result.Arrived.Equals(result.Entered))
            {
                // 링크: 도착 칸 중심에 놓는다. 도착 칸에서는 다시 발동하지 않는다(칸 규칙).
                _x = PlayTuning.CenterOf(result.Arrived.X);
                _y = PlayTuning.CenterOf(result.Arrived.Y);
                _hasPrev = false;
                _teleported = true;
                _pushTicks = 0;
            }

            _events.Add(new MotionEvent { Type = MotionEventType.Arrived, Direction = dir, Move = result });
        }

        /// <summary>몸이 그 칸(현재 방 좌표)에 겹치면 안 되는가.</summary>
        private bool Blocked(int cx, int cy, bool passive)
        {
            int lx = _session.X, ly = _session.Y;
            if (cx == lx && cy == ly)
            {
                return false;
            }

            if (cx < 0 || cy < 0 || cx >= _session.RoomWidth || cy >= _session.RoomHeight)
            {
                return true;
            }

            if (ExtraBlocked != null && ExtraBlocked(cx, cy))
            {
                return true;
            }

            int manhattan = Math.Abs(cx - lx) + Math.Abs(cy - ly);
            if (passive)
            {
                return _session.IsLinkTrigger(cx, cy) || !_session.IsOpenCell(cx, cy);
            }

            if (manhattan == 1)
            {
                if (_session.HasBlockAt(cx, cy))
                {
                    return true; // 블록은 정해진 틱 동안 밀기 전에는 벽처럼 막는다.
                }

                return !_session.CanMove(cx != lx ? DirOf(true, cx - lx) : DirOf(false, cy - ly));
            }

            return !_session.IsOpenCell(cx, cy);
        }

        /// <summary>
        /// 한 축 입력이 막혔을 때: 앞 칸이 열려 있으면 옆으로 통로 가운데에 맞춰 준다(모서리 보정).
        /// 앞 칸이 밀 수 있는 블록이면 밀기 틱을 센다. 밀고 있으면 true.
        /// </summary>
        private bool Assist(bool xAxis, int sign, int speed)
        {
            int pcx = PlayTuning.CellOf(_x), pcy = PlayTuning.CellOf(_y);
            int ax = xAxis ? pcx + sign : pcx;
            int ay = xAxis ? pcy : pcy + sign;
            int lx = _session.X, ly = _session.Y;
            MoveDirection dir = DirOf(xAxis, sign);
            bool neighbor = ax == lx + (xAxis ? sign : 0) && ay == ly + (xAxis ? 0 : sign);
            bool pushable = neighbor && _session.HasBlockAt(ax, ay) && _session.CanMove(dir) &&
                            (ExtraBlocked == null || !ExtraBlocked(ax, ay));
            if (!pushable && Blocked(ax, ay, false))
            {
                return false;
            }

            int lane = PlayTuning.CenterOf(xAxis ? pcy : pcx);
            int off = lane - (xAxis ? _y : _x);
            if (off != 0)
            {
                MoveAxis(!xAxis, Math.Max(-speed, Math.Min(speed, off)), false);
            }

            if (!pushable || _session.X != lx || _session.Y != ly)
            {
                return false;
            }

            if (Math.Abs(lane - (xAxis ? _y : _x)) > PlayTuning.PushAlignTolerance)
            {
                return false;
            }

            if (_pushDir != dir)
            {
                _pushDir = dir;
                _pushTicks = 0;
            }

            _pushTicks++;
            if (_pushTicks < PlayTuning.PushDelayTicks)
            {
                return true;
            }

            _pushTicks = 0;
            MoveResult result = _session.TryMove(dir);
            if (!result.Moved)
            {
                return false;
            }

            _hasPrev = true;
            _prevX = lx;
            _prevY = ly;
            _following = true;
            _followDir = dir;
            _events.Add(new MotionEvent { Type = MotionEventType.Arrived, Direction = dir, Move = result });
            return true;
        }

        /// <summary>블록을 민 뒤 비워진 칸으로 따라 들어간다(통로 가운데로 맞추며 앞으로).</summary>
        private void Follow()
        {
            Walking = true;
            bool xAxis = _followDir == MoveDirection.Left || _followDir == MoveDirection.Right;
            int sign = _followDir == MoveDirection.Right || _followDir == MoveDirection.Down ? 1 : -1;
            int speed = PlayTuning.PlayerSpeed;
            int lx = _session.X, ly = _session.Y;
            int lane = PlayTuning.CenterOf(xAxis ? ly : lx);
            int perp = xAxis ? _y : _x;
            perp += Math.Max(-speed, Math.Min(speed, lane - perp));
            int pos = (xAxis ? _x : _y) + sign * speed;
            int logical = xAxis ? lx : ly;
            int nx = xAxis ? pos : perp, ny = xAxis ? perp : pos;
            if (BodyBlocked != null && BodyBlocked(_x, _y, nx, ny))
            {
                // 적이 비워진 칸 쪽을 막고 있으면 따라 들어가기를 멈춘다(칸은 이미 옮겨졌고 중심은 떠난 칸에 남는다).
                _following = false;
                Walking = false;
                return;
            }

            if (PlayTuning.CellOf(pos) == logical)
            {
                _following = false;
            }

            if (xAxis)
            {
                _x = pos;
                _y = perp;
            }
            else
            {
                _y = pos;
                _x = perp;
            }
        }
    }
}
