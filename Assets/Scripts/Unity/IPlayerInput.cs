using DBV.Core.Dungeon.Solver;
using UnityEngine.InputSystem;

namespace DBV.Unity
{
    /// <summary>플레이어 입력 추상화. 테스트는 가짜 구현을 쓴다.</summary>
    public interface IPlayerInput
    {
        /// <summary>
        /// 지금 누르고 있는 이동(그리드 기준 축마다 -1/0/1, +x 오른쪽, +y 아래). 두 방향을 같이 누르면 대각선이고 반대 방향은 상쇄된다
        /// (docs/specs/_archive/combat-and-look.md §4.1, 8방향).
        /// </summary>
        void ReadMove(out int x, out int y);

        /// <summary>재시작 입력이 있었는지 알려 주고 플래그를 지운다.</summary>
        bool ConsumeRestart();

        /// <summary>상호작용(F) 입력이 있었는지 알려 주고 플래그를 지운다(docs/specs/_archive/m4-1-play-ux.md §4.2).</summary>
        bool ConsumeInteract();

        /// <summary>공격 입력이 있었는지 알려 주고 플래그를 지운다(docs/specs/_archive/combat-and-look.md §4.2).</summary>
        bool ConsumeAttack();

        void Enable();

        void Disable();
    }

    /// <summary>
    /// 코드로 정의한 Input System 액션(WASD/방향키/게임패드). 기존 InputSystem_Actions 에셋은 쓰지 않는다.
    /// </summary>
    public sealed class InputSystemPlayerInput : IPlayerInput
    {
        private readonly InputAction[] _moves = new InputAction[4];
        private readonly InputAction _restart;
        private readonly InputAction _interact;
        private readonly InputAction _attack;
        private bool _restartRequested;
        private bool _interactRequested;
        private bool _attackRequested;

        public InputSystemPlayerInput()
        {
            // 액션은 화면 기준 키(위/오른쪽/아래/왼쪽)로 두고, 격자 방향은 읽을 때 시점의 요로 정한다(ViewKeyMap).
            // 쿼터뷰(요 45°)에서는 W=우상단(동), D=우하단(남), S=좌하단(서), A=좌상단(북), 정면(요 0)에서는 W=북이다. 방향키/패드도 같다 [임시].
            _moves[(int)ScreenKey.Up] = Make("<Keyboard>/w", "<Keyboard>/upArrow", "<Gamepad>/dpad/up", "<Gamepad>/leftStick/up");
            _moves[(int)ScreenKey.Right] = Make("<Keyboard>/d", "<Keyboard>/rightArrow", "<Gamepad>/dpad/right", "<Gamepad>/leftStick/right");
            _moves[(int)ScreenKey.Down] = Make("<Keyboard>/s", "<Keyboard>/downArrow", "<Gamepad>/dpad/down", "<Gamepad>/leftStick/down");
            _moves[(int)ScreenKey.Left] = Make("<Keyboard>/a", "<Keyboard>/leftArrow", "<Gamepad>/dpad/left", "<Gamepad>/leftStick/left");

            _restart = new InputAction("Restart", InputActionType.Button);
            _restart.AddBinding("<Keyboard>/r");
            _restart.AddBinding("<Gamepad>/start");
            _restart.performed += ctx => _restartRequested = true;

            // 상호작용은 F 키, 게임패드 North(Y/△) [임시]. 게임패드 West(X/□)는 공격이 쓴다. 한 번 누를 때 한 번만 발동한다.
            _interact = new InputAction("Interact", InputActionType.Button);
            _interact.AddBinding("<Keyboard>/f");
            _interact.AddBinding("<Gamepad>/buttonNorth");
            _interact.performed += ctx => _interactRequested = true;

            // 공격은 Space, J, 게임패드 West(X/□) (docs/specs/_archive/combat-and-look.md §4.2).
            _attack = new InputAction("Attack", InputActionType.Button);
            _attack.AddBinding("<Keyboard>/space");
            _attack.AddBinding("<Keyboard>/j");
            _attack.AddBinding("<Gamepad>/buttonWest");
            _attack.performed += ctx => _attackRequested = true;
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

        public void ReadMove(out int x, out int y)
        {
            x = 0;
            y = 0;
            float yaw = ViewSetting.Current.Yaw;
            for (int i = 0; i < 4; i++)
            {
                if (!_moves[i].IsPressed())
                {
                    continue;
                }

                int dx;
                int dy;
                ViewKeyMap.Delta(ViewKeyMap.Map((ScreenKey)i, yaw), out dx, out dy);
                x += dx;
                y += dy;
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

        public bool ConsumeAttack()
        {
            bool r = _attackRequested;
            _attackRequested = false;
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
            _attack.Enable();
        }

        public void Disable()
        {
            for (int i = 0; i < 4; i++)
            {
                _moves[i].Disable();
            }

            _restart.Disable();
            _interact.Disable();
            _attack.Disable();
        }
    }
}
