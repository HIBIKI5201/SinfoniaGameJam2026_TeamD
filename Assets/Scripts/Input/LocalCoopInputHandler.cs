using GravityGame.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GravityGame.Input
{
    /// <summary>
    /// 1人分の入力を読み取る。Input System のキーボードとゲームパッドを直接読むので、設定なしで動く。
    /// キーボード1台で2人遊ぶことも、ゲームパッド2台で遊ぶこともできる。
    ///
    /// 【1P キーボード】移動 A/D、ジャンプ W、射撃 F か 左Shift、重力反転(↑) Q か E
    /// 【2P キーボード】移動 ←/→、ジャンプ ↑、射撃 右Shift か Enter か テンキー0、重力反転(↓) 右Ctrl か / か テンキーEnter
    /// 【ゲームパッド】  1P は1台目、2P は2台目。移動 左スティック/十字キー、ジャンプ A(×)、
    ///                   射撃 X(□) か 右トリガー、重力反転 Y(△) か LB/RB(L1/R1)
    /// </summary>
    // 他のスクリプトの Update より先に入力を読むため、実行順を早めにしている
    [DefaultExecutionOrder(-100)]
    public class LocalCoopInputHandler : MonoBehaviour
    {
        // 左右入力の最大値（キーを押したときは右 = +1、左 = -1 として扱う）
        private const float MaxMoveInput = 1f;

        // 右トリガーをこれ以上押し込んだら「射撃ボタンを押している」とみなす（0〜1）
        private const float TriggerPressThreshold = 0.5f;

        [Header("プレイヤー")]
        [Tooltip("どちらのプレイヤーの入力を読むか。")]
        [SerializeField] private PlayerId _playerId = PlayerId.Player1;

        [Header("使う入力デバイス")]
        [Tooltip("キーボードを使うか。")]
        [SerializeField] private bool _isKeyboardEnabled = true;

        [Tooltip("ゲームパッドを使うか。")]
        [SerializeField] private bool _isGamepadEnabled = true;

        [Header("ゲームパッド")]
        [Tooltip("スティックをこれより小さく倒したときは無視する（0〜1）。")]
        [Range(0f, 1f)]
        [SerializeField] private float _stickDeadzone = 0.25f;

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

        /// <summary>読み取るプレイヤー番号を変更する（PlayerController とのズレ防止用）。</summary>
        public void SetPlayerId(PlayerId id)
        {
            _playerId = id;
        }

        private void Update()
        {
            float moveX = 0f;
            bool wasJumpPressed = false;
            bool isFireHeld = false;
            bool wasFlipPressed = false;

            // ---- キーボード ----
            Keyboard keyboard = Keyboard.current;
            if (_isKeyboardEnabled && keyboard != null)
            {
                if (_playerId == PlayerId.Player1)
                {
                    if (keyboard.aKey.isPressed) moveX -= MaxMoveInput;
                    if (keyboard.dKey.isPressed) moveX += MaxMoveInput;
                    wasJumpPressed = keyboard.wKey.wasPressedThisFrame;
                    isFireHeld = keyboard.fKey.isPressed || keyboard.leftShiftKey.isPressed;
                    wasFlipPressed = keyboard.qKey.wasPressedThisFrame || keyboard.eKey.wasPressedThisFrame;
                }
                else
                {
                    if (keyboard.leftArrowKey.isPressed) moveX -= MaxMoveInput;
                    if (keyboard.rightArrowKey.isPressed) moveX += MaxMoveInput;
                    wasJumpPressed = keyboard.upArrowKey.wasPressedThisFrame;
                    isFireHeld = keyboard.rightShiftKey.isPressed
                        || keyboard.enterKey.isPressed
                        || keyboard.numpad0Key.isPressed;
                    wasFlipPressed = keyboard.rightCtrlKey.wasPressedThisFrame
                        || keyboard.slashKey.wasPressedThisFrame
                        || keyboard.numpadEnterKey.wasPressedThisFrame;
                }
            }

            // ---- ゲームパッド（プレイヤー番号と同じ番号のパッドを使う） ----
            int padIndex = (int)_playerId;
            if (_isGamepadEnabled && padIndex < Gamepad.all.Count)
            {
                Gamepad gamepad = Gamepad.all[padIndex];

                // スティックと十字キーのうち、大きく倒している方を使う
                float stickX = gamepad.leftStick.x.ReadValue();
                if (Mathf.Abs(stickX) < _stickDeadzone)
                {
                    stickX = 0f;
                }
                float dpadX = gamepad.dpad.x.ReadValue();
                float padMoveX = Mathf.Abs(stickX) > Mathf.Abs(dpadX) ? stickX : dpadX;

                // キーボードとゲームパッドのうち、大きい入力を採用する
                if (Mathf.Abs(padMoveX) > Mathf.Abs(moveX))
                {
                    moveX = padMoveX;
                }

                wasJumpPressed = wasJumpPressed || gamepad.buttonSouth.wasPressedThisFrame;
                isFireHeld = isFireHeld || gamepad.buttonWest.isPressed || gamepad.rightTrigger.ReadValue() >= TriggerPressThreshold;
                wasFlipPressed = wasFlipPressed
                    || gamepad.buttonNorth.wasPressedThisFrame
                    || gamepad.rightShoulder.wasPressedThisFrame
                    || gamepad.leftShoulder.wasPressedThisFrame;
            }

            // ---- 結果を公開プロパティに入れる ----
            MoveX = Mathf.Clamp(moveX, -MaxMoveInput, MaxMoveInput);
            WasJumpPressedThisFrame = wasJumpPressed;
            WasGravityFlipPressedThisFrame = wasFlipPressed;

            // 射撃は「押した瞬間」「離した瞬間」を、前のフレームとの差で求める
            // （キーボードとゲームパッドを混ぜても正しく判定できる）
            bool wasFireHeld = IsFireHeld;
            IsFireHeld = isFireHeld;
            WasFirePressedThisFrame = isFireHeld && !wasFireHeld;
            WasFireReleasedThisFrame = !isFireHeld && wasFireHeld;
        }
    }
}
