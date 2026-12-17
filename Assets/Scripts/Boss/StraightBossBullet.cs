namespace GravityGame.Boss
{
    /// <summary>
    /// まっすぐ飛ぶだけの、いちばんシンプルなボスの弾（お手本）。
    ///
    /// 【新しい弾を作るときのテンプレート】
    /// このファイルをコピーして、クラス名とファイル名を同じ名前に変えれば、新しい弾の土台ができる。
    /// スピード・ダメージ・寿命・当たり判定・プレイヤーへのダメージ処理などは、
    /// すべて親クラスの BossBulletBase がやってくれるので、ここには「動きの違い」だけを書けばよい。
    ///
    /// 動きを変えたいときは、下のコメントを外して UpdateMovement を書き換える。
    /// 例：WaveBossBullet.cs（波のように揺れながら飛ぶ弾）を参考にする。
    /// </summary>
    public class StraightBossBullet : BossBulletBase
    {
        // まっすぐ飛ぶだけなので、何も書かなくてよい。
        // 親クラス（BossBulletBase）の UpdateMovement が「向き × スピード」で飛ばしてくれる。

        // ---- 動きを変えたいときの書き方（例）----
        //
        // protected override void UpdateMovement(float deltaTime)
        // {
        //     // ここに自分の弾の動きを書く。
        //     // MoveDirection（飛ぶ向き）、Speed（スピード）、ElapsedTime（撃たれてからの秒数）、
        //     // TargetPlayer（狙っているプレイヤー）などが使える。
        //     Rigidbody.linearVelocity = MoveDirection * Speed;
        // }
        //
        // ---- 撃たれた瞬間に何かしたいときの書き方（例）----
        //
        // protected override void OnFired()
        // {
        //     // 発射音を鳴らす、色を変える など
        // }
    }
}
