using System.Collections.Generic;
using GravityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Utilities;

namespace GravityGame.Input
{
    /// <summary>
    /// 1人分の入力を読み取る。キーやボタンの割り当ては Input Actions アセット
    /// （Assets/Settings/InputSystem_Actions.inputactions）の "Player1" "Player2" "Shared" マップで決める。
    /// アセットで割り当てを変えて保存するだけで、ゲームにそのまま反映される。
    /// キーボード1台で2人遊ぶことも、ゲームパッド2台で遊ぶこともできる。
    ///
    /// 【初期の割り当て】
    /// 【1P キーボード】移動 A/D、ジャンプ Space か W、射撃 F か 左Shift、重力反転(↑) Q か E
    /// 【2P キーボード】移動 ←/→、ジャンプ Space か ↑、射撃 右Shift か Enter か テンキー0、
    ///                   重力反転(↓) 右Ctrl か / か テンキーEnter
    /// 【ゲームパッド】  1P は1台目、2P は2台目。移動 左スティック/十字キー、ジャンプ A(×)、
    ///                   射撃 X(□) か 右トリガー、重力反転 Y(△) か LB/RB(L1/R1)
    ///
    /// 【射撃（攻撃の共有 ON のとき。初期設定）】
    ///   1人で2キャラを動かしやすくするため、1P と 2P が同時に射撃する（長押しで溜め射撃）。
    ///   "Shared" マップの Fire（F・Shift(左右)・Enter・テンキー0、どのパッドの X(□)・右トリガー）で2人とも撃つ。
    /// 【射撃（攻撃の共有 OFF のとき）】
    ///   自分のマップ（"Player1" か "Player2"）の Fire で撃つ。ゲームパッドは自分の番号のパッドだけ。
    ///   ON / OFF は Inspector の「攻撃の共有」で切り替える。
    /// </summary>
    // 他のスクリプトの Update より先に入力を読むため、実行順を早めにしている
    [DefaultExecutionOrder(-100)]
    public class LocalCoopInputHandler : MonoBehaviour
    {
        // 左右入力の最大値（右 = +1、左 = -1）
        private const float MaxMoveInput = 1f;

        // Input Actions アセットの中のマップ名
        private const string Player1MapName = "Player1";
        private const string Player2MapName = "Player2";
        private const string SharedMapName = "Shared";

        // マップの中のアクション名
        private const string MoveActionName = "Move";
        private const string JumpActionName = "Jump";
        private const string FireActionName = "Fire";
        private const string GravityFlipActionName = "GravityFlip";

        [Header("プレイヤー")]
        [Tooltip("どちらのプレイヤーの入力を読むか。")]
        [SerializeField] private PlayerId _playerId = PlayerId.Player1;

        [Header("入力設定")]
        [Tooltip("キー割り当てを書いた Input Actions アセット。空なら Project Settings の Input System Package で設定したアセットを使う。")]
        [SerializeField] private InputActionAsset _inputActions;

        [Header("使う入力デバイス")]
        [Tooltip("キーボードを使うか。")]
        [SerializeField] private bool _isKeyboardEnabled = true;

        [Tooltip("ゲームパッドを使うか。")]
        [SerializeField] private bool _isGamepadEnabled = true;

        [Header("ゲームパッド")]
        [Tooltip("スティックをこれより小さく倒したときは無視する（0〜1）。")]
        [Range(0f, 1f)]
        [SerializeField] private float _stickDeadzone = 0.25f;

        [Header("攻撃の共有")]
        [Tooltip("ON のとき、共通攻撃キー（Shared マップの Fire）で 1P と 2P の両方が同時に射撃する。")]
        [SerializeField] private bool _isSharedFireEnabled = true;

        // 自分専用に複製した Input Actions アセット（1P と 2P で原本を取り合わないようにするため）
        private InputActionAsset _runtimeActions;

        // 自分のプレイヤー用マップ（Player1 か Player2）と、2人共通のマップ（Shared）
        private InputActionMap _playerMap;
        private InputActionMap _sharedMap;

        // 読み取るアクション
        private InputAction _moveAction;
        private InputAction _jumpAction;
        private InputAction _fireAction;
        private InputAction _gravityFlipAction;
        private InputAction _sharedFireAction;

        /// <summary>左右の移動入力（-1 〜 1）。</summary>
        public float MoveX { get; private set; }

        /// <summary>このフレームにジャンプボタンが押されたら true。</summary>
        public bool WasJumpPressedThisFrame { get; private set; }

        /// <summary>射撃ボタンを押している間 true。</summary>
        public bool IsFireHeld { get; private set; }

        /// <summary>このフレームに射撃ボタンが押されたら true。</summary>
        public bool WasFirePressedThisFrame { get; private set; }

        /// <summary>このフレームに射撃ボタンが離されたら true。</summary>
        public bool WasFireReleasedThisFrame { get; private set; }

        /// <summary>このフレームに重力反転ボタンが押されたら true。</summary>
        public bool WasGravityFlipPressedThisFrame { get; private set; }

        /// <summary>どちらのプレイヤーの入力か。</summary>
        public PlayerId PlayerId => _playerId;

        /// <summary>1つの共通攻撃キーで 1P と 2P が同時に射撃するモードなら true。</summary>
        public bool IsSharedFireEnabled => _isSharedFireEnabled;

        /// <summary>読み取るプレイヤー番号を変更する（PlayerController とのズレ防止用）。</summary>
        public void SetPlayerId(PlayerId id)
        {
            _playerId = id;

            // まだ準備前なら、番号を覚えるだけでよい（OnEnable で正しいマップが選ばれる）
            if (_runtimeActions == null)
            {
                return;
            }

            // すでに準備済みなら、古いマップを止めて新しい番号のマップに切り替える
            if (_playerMap != null)
            {
                _playerMap.Disable();
            }
            SelectPlayerMap();
            RefreshDevices();
            if (isActiveAndEnabled && _playerMap != null)
            {
                _playerMap.Enable();
            }
        }

        private void Awake()
        {
            InitializeActions();
        }

        private void OnEnable()
        {
            InitializeActions();
            RefreshDevices();

            if (_playerMap != null)
            {
                _playerMap.Enable();
            }
            if (_sharedMap != null)
            {
                _sharedMap.Enable();
            }

            // ゲームパッドを抜き差ししたときに、割り当てをやり直す
            InputSystem.onDeviceChange += OnDeviceChange;
        }

        private void OnDisable()
        {
            InputSystem.onDeviceChange -= OnDeviceChange;

            if (_playerMap != null)
            {
                _playerMap.Disable();
            }
            if (_sharedMap != null)
            {
                _sharedMap.Disable();
            }

            // 止めている間に入力が残らないよう、すべて 0 / false に戻す
            ResetInputValues();
        }

        private void OnDestroy()
        {
            if (_runtimeActions != null)
            {
                Destroy(_runtimeActions);
                _runtimeActions = null;
            }
        }

        private void Update()
        {
            // ---- 移動 ----
            float moveX = _moveAction != null ? _moveAction.ReadValue<float>() : 0f;
            if (Mathf.Abs(moveX) < _stickDeadzone)
            {
                moveX = 0f;
            }
            else
            {
                moveX = Mathf.Clamp(moveX, -MaxMoveInput, MaxMoveInput);
            }
            MoveX = moveX;

            // ---- ジャンプ・重力反転（押した瞬間だけ true） ----
            WasJumpPressedThisFrame = _jumpAction != null && _jumpAction.WasPressedThisFrame();
            WasGravityFlipPressedThisFrame = _gravityFlipAction != null && _gravityFlipAction.WasPressedThisFrame();

            // ---- 射撃：共有 ON なら Shared マップ、OFF なら自分のマップの Fire を見る ----
            bool isFireHeld;
            if (_isSharedFireEnabled && _sharedFireAction != null)
            {
                isFireHeld = _sharedFireAction.IsPressed();
            }
            else
            {
                isFireHeld = _fireAction != null && _fireAction.IsPressed();
            }

            // 射撃は「押した瞬間」「離した瞬間」を、前のフレームとの差で求める
            bool wasFireHeld = IsFireHeld;
            IsFireHeld = isFireHeld;
            WasFirePressedThisFrame = isFireHeld && !wasFireHeld;
            WasFireReleasedThisFrame = !isFireHeld && wasFireHeld;
        }

        /// <summary>
        /// Input Actions アセットを自分専用に複製して、使うマップとアクションを探す。
        /// すでに準備済みなら何もしない。
        /// </summary>
        private void InitializeActions()
        {
            if (_runtimeActions != null)
            {
                return;
            }

            // Inspector で未設定なら、Project Settings で設定したアセットを使う
            InputActionAsset sourceAsset = _inputActions != null ? _inputActions : InputSystem.actions;
            if (sourceAsset == null)
            {
                Debug.LogWarning($"[LocalCoopInputHandler] {name}: Input Actions アセットが見つかりません。入力を読めません。", this);
                return;
            }

            // 原本をそのまま使うと 1P と 2P でデバイス設定を上書きし合うので、複製して使う
            _runtimeActions = Instantiate(sourceAsset);

            _sharedMap = _runtimeActions.FindActionMap(SharedMapName);
            if (_sharedMap == null)
            {
                Debug.LogWarning($"[LocalCoopInputHandler] {name}: マップ \"{SharedMapName}\" が見つかりません。共通射撃は使えません。", this);
            }
            _sharedFireAction = FindAction(_sharedMap, FireActionName);

            SelectPlayerMap();
        }

        /// <summary>今のプレイヤー番号に合うマップ（Player1 か Player2）を選び、アクションを探し直す。</summary>
        private void SelectPlayerMap()
        {
            string mapName = _playerId == PlayerId.Player1 ? Player1MapName : Player2MapName;
            _playerMap = _runtimeActions.FindActionMap(mapName);
            if (_playerMap == null)
            {
                Debug.LogWarning($"[LocalCoopInputHandler] {name}: マップ \"{mapName}\" が見つかりません。入力を読めません。", this);
            }

            _moveAction = FindAction(_playerMap, MoveActionName);
            _jumpAction = FindAction(_playerMap, JumpActionName);
            _fireAction = FindAction(_playerMap, FireActionName);
            _gravityFlipAction = FindAction(_playerMap, GravityFlipActionName);
        }

        /// <summary>マップの中からアクションを探す。見つからなければ警告を出して null を返す。</summary>
        private InputAction FindAction(InputActionMap map, string actionName)
        {
            if (map == null)
            {
                return null;
            }

            InputAction action = map.FindAction(actionName);
            if (action == null)
            {
                Debug.LogWarning($"[LocalCoopInputHandler] {name}: マップ \"{map.name}\" にアクション \"{actionName}\" が見つかりません。", this);
            }
            return action;
        }

        /// <summary>
        /// どのデバイスの入力を受け付けるかを決め直す。
        /// 自分のマップ：キーボードとマウス、自分の番号のゲームパッドだけ。
        /// Shared マップ：使う設定になっているデバイスすべて。
        /// </summary>
        private void RefreshDevices()
        {
            if (_playerMap != null)
            {
                List<InputDevice> devices = new List<InputDevice>();
                if (_isKeyboardEnabled)
                {
                    AddKeyboardAndMouse(devices);
                }

                int padIndex = (int)_playerId;
                if (_isGamepadEnabled && padIndex < Gamepad.all.Count)
                {
                    devices.Add(Gamepad.all[padIndex]);
                }

                // 0台でも空の一覧を入れる（null にすると、他の人のパッドまで反応してしまう）
                _playerMap.devices = new ReadOnlyArray<InputDevice>(devices.ToArray());
            }

            if (_sharedMap != null)
            {
                if (_isKeyboardEnabled && _isGamepadEnabled)
                {
                    // null は「すべてのデバイスを受け付ける」という意味
                    _sharedMap.devices = null;
                }
                else
                {
                    List<InputDevice> devices = new List<InputDevice>();
                    if (_isKeyboardEnabled)
                    {
                        AddKeyboardAndMouse(devices);
                    }
                    if (_isGamepadEnabled)
                    {
                        foreach (Gamepad gamepad in Gamepad.all)
                        {
                            devices.Add(gamepad);
                        }
                    }
                    _sharedMap.devices = new ReadOnlyArray<InputDevice>(devices.ToArray());
                }
            }
        }

        /// <summary>つながっているキーボードとマウスを一覧に足す。</summary>
        private static void AddKeyboardAndMouse(List<InputDevice> devices)
        {
            if (Keyboard.current != null)
            {
                devices.Add(Keyboard.current);
            }
            if (Mouse.current != null)
            {
                devices.Add(Mouse.current);
            }
        }

        /// <summary>デバイスがつながった・外れたときに呼ばれる。</summary>
        private void OnDeviceChange(InputDevice device, InputDeviceChange change)
        {
            if (change == InputDeviceChange.Added
                || change == InputDeviceChange.Removed
                || change == InputDeviceChange.Reconnected
                || change == InputDeviceChange.Disconnected)
            {
                RefreshDevices();
            }
        }

        /// <summary>公開している入力の値を、すべて 0 / false に戻す。</summary>
        private void ResetInputValues()
        {
            MoveX = 0f;
            WasJumpPressedThisFrame = false;
            IsFireHeld = false;
            WasFirePressedThisFrame = false;
            WasFireReleasedThisFrame = false;
            WasGravityFlipPressedThisFrame = false;
        }
    }
}
