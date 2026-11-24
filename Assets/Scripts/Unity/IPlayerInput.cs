using DBV.Core.Dungeon.Solver;
using UnityEngine.InputSystem;

namespace DBV.Unity
{
    /// <summary>플레이어 입력 추상화. 테스트는 가짜 구현을 쓴다.</summary>
    public interface IPlayerInput
    {
        /// <summary>지금 누르고 있는 이동 방향. 여러 개면 가장 최근에 누른 것. 없으면 null.</summary>
        MoveDirection? Held { get; }

        /// <summary>재시작 입력이 있었는지 알려 주고 플래그를 지운다.</summary>
        bool ConsumeRestart();

        /// <summary>상호작용(F) 입력이 있었는지 알려 주고 플래그를 지운다(docs/specs/_archive/m4-1-play-ux.md §4.2).</summary>
        bool ConsumeInteract();

        void Enable();

        void Disable();
    }

    /// <summary>
    /// 코드로 정의한 Input System 액션(WASD/방향키/게임패드). 기존 InputSystem_Actions 에셋은 쓰지 않는다.
    /// </summary>
    public sealed class InputSystemPlayerInput : IPlayerInput
    {
        private readonly InputAction[] _moves = new InputAction[4];
        private readonly int[] _pressOrder = new int[4];
        private readonly InputAction _restart;
        private readonly InputAction _interact;
        private int _counter;
        private bool _restartRequested;
        private bool _interactRequested;

        public InputSystemPlayerInput()
        {
            // 쿼터뷰(요 45°)에서 격자 북쪽(Up)은 화면 좌상단이다. 키 배치를 시계 방향으로 45° 돌려
            // W=우상단(동), D=우하단(남), S=좌하단(서), A=좌상단(북)으로 맞춘다. 방향키/패드도 같다 [임시].
            _moves[(int)MoveDirection.Right] = Make("<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
            _moves[(int)MoveDirection.Down] = Make("<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
            _moves[(int)MoveDirection.Left] = Make("<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
            _moves[(int)MoveDirection.Up] = Make("<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                _moves[i].started += ctx => _pressOrder[index] = ++_counter;
            }

            _restart = new InputAction("Restart", InputActionType.Button);
            _restart.AddBinding("<Keyboard>/r");
            _restart.AddBinding("<Gamepad>/start");
            _restart.performed += ctx => _restartRequested = true;

            // 상호작용은 F 키, 게임패드 West(X/□) [임시]. 한 번 누를 때 한 번만 발동한다.
            _interact = new InputAction("Interact", InputActionType.Button);
            _interact.AddBinding("<Keyboard>/f");
            _interact.AddBinding("<Gamepad>/buttonWest");
            _interact.performed += ctx => _interactRequested = true;
        }

        private static InputAction Make(params string[] bindings)
        {
            var action = new InputAction("Move", InputActionType.Button);
            foreach (string b in bindings)
            {
                action.AddBinding(b);
            }

            return action;
        }

        public MoveDirection? Held
        {
            get
            {
                int best = -1;
                int bestOrder = 0;
                for (int i = 0; i < 4; i++)
                {
                    if (_moves[i].IsPressed() && (best < 0 || _pressOrder[i] > bestOrder))
                    {
                        best = i;
                        bestOrder = _pressOrder[i];
                    }
                }

                return best < 0 ? (MoveDirection?)null : (MoveDirection)best;
            }
        }

        public bool ConsumeRestart()
        {
            bool r = _restartRequested;
            _restartRequested = false;
            return r;
        }

        public bool ConsumeInteract()
        {
            bool r = _interactRequested;
            _interactRequested = false;
            return r;
        }

        public void Enable()
        {
            for (int i = 0; i < 4; i++)
            {
                _moves[i].Enable();
            }

            _restart.Enable();
            _interact.Enable();
        }

        public void Disable()
        {
            for (int i = 0; i < 4; i++)
            {
                _moves[i].Disable();
            }

            _restart.Disable();
            _interact.Disable();
        }
    }
}
