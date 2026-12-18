namespace GravityGame.Core
{
    /// <summary>
    /// ゲーム全体の進行ステート。
    /// </summary>
    public enum GameState
    {
        /// <summary>タイトル画面。</summary>
        Title,
        /// <summary>逃げるボスを追いかけている最中。</summary>
        Chase,
        /// <summary>ボス戦の最中。</summary>
        Boss,
        /// <summary>ボスを倒してクリア。</summary>
        Clear,
        /// <summary>ゲームオーバー。</summary>
        GameOver,
    }

    /// <summary>
    /// プレイヤー番号。数値は Gamepad.all のインデックスとしても使う。
    /// </summary>
    public enum PlayerId
    {
        Player1 = 0,
        Player2 = 1,
    }

    /// <summary>
    /// 重力の向き。数値は Y 方向の符号（下向き = -1, 上向き = +1）。
    /// </summary>
    public enum GravityDirection
    {
        /// <summary>下向き（みんな床に立つ）。</summary>
        Down = -1,
        /// <summary>上向き（みんな天井に立つ）。</summary>
        Up = 1,
    }
}
