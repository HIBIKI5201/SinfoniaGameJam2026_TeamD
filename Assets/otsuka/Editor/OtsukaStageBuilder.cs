using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GravityGame.Editor
{
    /// <summary>
    /// 大塚用：4フェーズのステージを、今開いているシーンに自動で並べるメニュー。
    /// （Tools → Otsuka → 4フェーズのステージを組み立てる）
    ///
    /// 【ステージ構成】大破した宇宙船内部で、逃げるボスを追いかける横スクロール。
    ///   Phase 1 導入・操作習得 … 広くシンプル。雑魚と瓦礫で、射撃と重力反転を覚える。
    ///   Phase 2 ギミック・戦闘 … 床と天井の両方に障害物・敵。反転と射撃を組み合わせて進む。
    ///   Phase 3 ボスの猛攻     … 雑魚とギミックが増える。避けながら追い詰める。
    ///   Phase 4 ボス決戦       … 固定画面のボス部屋。遮蔽物と瓦礫を使って戦う。
    ///
    /// 【座標の目安】（MockPlayScene の床・天井・ボス部屋の位置に合わせている）
    ///   床の上面 Y = -5.5 / 天井の下面 Y = 5.5 / プレイヤーのスタート X = -15 / ボス部屋 X = 44〜72
    ///   地上敵は Y = -5、天井に付ける瓦礫は Y = 4.8、床から立つ壁は Y = -3.5、天井から下がる壁は Y = 3.5
    ///
    /// 配置を変えたいときは、下の BuildPhase1〜4 の数字を書き換えてもう一度メニューを実行する。
    /// 組み立てたあとは、Scene で直接動かして調整してもよい（もう一度実行すると作り直しになるので注意）。
    /// </summary>
    public static class OtsukaStageBuilder
    {
        // 組み立てた部品をまとめる親オブジェクトの名前
        private const string RootName = "OtsukaStage";

        // 共有の組み立て（StagePalette.BuildCourse）で作られるグループの名前。あれば消すか聞く
        private static readonly string[] OldCourseGroupNames = { "01 Intro", "02 Flight", "03 Pursuit", "04 Arena" };

        // 使う部品（共有のプレハブ。中身は変えずに、置くだけ）
        private const string GroundEnemy = "Assets/Prefabs/Enemies/GroundAlienEnemy.prefab";
        private const string FlyingEnemy = "Assets/Prefabs/Enemies/FlyingShooterAlien.prefab";
        private const string Debris = "Assets/Prefabs/Gimmicks/ReleasableFallingDebris.prefab";
        private const string Gate = "Assets/Prefabs/MapParts/AirGapGate.prefab";
        private const string Cover = "Assets/Prefabs/MapParts/BossCoverBlock.prefab";
        private const string Wall = "Assets/Prefabs/MapParts/WallBlock_1x4.prefab";

        // よく使う高さ（Y 座標）
        private const float OnFloor = -5f;        // 地上敵を床に立たせる高さ
        private const float DebrisOnCeiling = 4.8f;
        private const float DebrisOnFloor = -4.8f;
        private const float WallFromFloor = -3.5f;
        private const float WallFromCeiling = 3.5f;
        private const float CoverOnFloor = -4.2f;
        private const float CoverOnCeiling = 4.2f;
        private const float Middle = 0f;

        // 今組み立て中のグループ（Add で置いた部品はここに入る）
        private static Transform s_currentGroup;

        [MenuItem("Tools/Otsuka/4フェーズのステージを組み立てる")]
        private static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("ステージの組み立て", "再生を止めてから実行してください。", "OK");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            bool shouldBuild = EditorUtility.DisplayDialog("ステージの組み立て",
                $"今開いているシーン「{scene.name}」に、4フェーズのステージを並べます。\n" +
                "組み立てたあとは Ctrl+S で保存してください（Ctrl+Z で取り消せます）。",
                "組み立てる", "やめる");
            if (!shouldBuild)
            {
                return;
            }

            RemoveOldStage();

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Otsuka Stage");

            BuildPhase1(root.transform);
            BuildPhase2(root.transform);
            BuildPhase3(root.transform);
            BuildPhase4(root.transform);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log($"[OtsukaStageBuilder] 「{scene.name}」に4フェーズのステージを組み立てました。Ctrl+S で保存してください。");
        }

        /// <summary>前に組み立てたステージや、共有の組み立てで作られたグループがあれば、消すか聞いて消す。</summary>
        private static void RemoveOldStage()
        {
            GameObject oldRoot = GameObject.Find(RootName);
            if (oldRoot != null)
            {
                Undo.DestroyObjectImmediate(oldRoot);
            }

            bool hasOldCourse = false;
            foreach (string groupName in OldCourseGroupNames)
            {
                if (GameObject.Find(groupName) != null)
                {
                    hasOldCourse = true;
                }
            }
            if (!hasOldCourse)
            {
                return;
            }

            bool shouldRemove = EditorUtility.DisplayDialog("ステージの組み立て",
                "前のコース（01 Intro 〜 04 Arena）がシーンにあります。重なるので消しますか？",
                "消す", "残す");
            if (!shouldRemove)
            {
                return;
            }

            foreach (string groupName in OldCourseGroupNames)
            {
                GameObject group = GameObject.Find(groupName);
                if (group != null)
                {
                    Undo.DestroyObjectImmediate(group);
                }
            }
        }

        // ------------------------------------------------------------
        // Phase 1｜導入・操作習得（X -15 〜 3）
        // 広くシンプル。まず雑魚を撃つ → 床の壁で重力反転を覚える → 瓦礫で3体まとめて倒す。
        // ------------------------------------------------------------
        private static void BuildPhase1(Transform root)
        {
            StartGroup(root, "Phase1_Intro");

            // 射撃の練習：床に雑魚が2体
            Add(GroundEnemy, -9f, OnFloor);
            Add(GroundEnemy, -7f, OnFloor);

            // 重力反転の練習：床から立つ壁。天井へ反転しないと進めない
            Add(Wall, -4f, WallFromFloor);

            // 瓦礫の練習：床の雑魚3体の真上（天井）に瓦礫。撃って反転すると落ちてまとめて倒せる
            Add(GroundEnemy, 0f, OnFloor);
            Add(GroundEnemy, 1f, OnFloor);
            Add(GroundEnemy, 2f, OnFloor);
            Add(Debris, 1f, DebrisOnCeiling);
        }

        // ------------------------------------------------------------
        // Phase 2｜ギミック・戦闘（X 4 〜 23）
        // 床と天井に交互に障害物。反転しながら、飛行敵・空中ゲートを抜ける。
        // ------------------------------------------------------------
        private static void BuildPhase2(Transform root)
        {
            StartGroup(root, "Phase2_Gimmick");

            // 天井から下がる壁 → 床へ戻る
            Add(Wall, 6f, WallFromCeiling);
            Add(GroundEnemy, 8f, OnFloor);
            Add(GroundEnemy, 9f, OnFloor);

            // 空中に飛行敵。床からも天井からも狙える高さ
            Add(FlyingEnemy, 11f, 1f);

            // 床の壁 → 天井へ。天井側の瓦礫は床の雑魚の上
            Add(Wall, 16f, WallFromFloor);
            Add(GroundEnemy, 17f, OnFloor);
            Add(GroundEnemy, 18f, OnFloor);

            // 空中ゲート：反転の途中で真ん中の隙間を抜ける
            Add(Gate, 20.5f, Middle);

            // 床側の瓦礫：重力が上のとき、天井に集まった雑魚へ落ちる
            Add(Debris, 22.5f, DebrisOnFloor);
            Add(FlyingEnemy, 23f, -2f);
        }

        // ------------------------------------------------------------
        // Phase 3｜ボスの猛攻（X 24 〜 43）
        // 敵とギミックの密度を上げて、テンポよく撃ちながら進む。
        // ------------------------------------------------------------
        private static void BuildPhase3(Transform root)
        {
            StartGroup(root, "Phase3_Rush");

            // 雑魚の群れ＋真上の瓦礫
            Add(GroundEnemy, 25f, OnFloor);
            Add(GroundEnemy, 26f, OnFloor);
            Add(GroundEnemy, 27f, OnFloor);
            Add(Debris, 26f, DebrisOnCeiling);

            // 上下から撃ってくる飛行敵
            Add(FlyingEnemy, 29f, 3f);
            Add(FlyingEnemy, 31f, -3f);

            // 天井の壁で、反転のタイミングを詰める
            Add(Wall, 35f, WallFromCeiling);
            Add(GroundEnemy, 36.5f, OnFloor);

            // 空中ゲート → 最後の群れ
            Add(Gate, 38.5f, Middle);
            Add(GroundEnemy, 40f, OnFloor);
            Add(GroundEnemy, 41f, OnFloor);
            Add(FlyingEnemy, 42f, 2f);
        }

        // ------------------------------------------------------------
        // Phase 4｜ボス決戦（ボス部屋 X 44 〜 72）
        // 床と天井に交互に遮蔽物。瓦礫を落としてボスにぶつけたり、雑魚を一掃したりできる。
        // ------------------------------------------------------------
        private static void BuildPhase4(Transform root)
        {
            StartGroup(root, "Phase4_Arena");

            Add(Cover, 50f, CoverOnFloor);
            Add(Cover, 54f, CoverOnCeiling);
            Add(Cover, 62f, CoverOnFloor);
            Add(Cover, 66f, CoverOnCeiling);

            Add(Debris, 52f, DebrisOnCeiling);
            Add(Debris, 64f, DebrisOnFloor);
        }

        // ------------------------------------------------------------
        // 部品を置くための小さな関数
        // ------------------------------------------------------------

        /// <summary>フェーズのグループ（空のオブジェクト）を作り、これから置く部品の入れ先にする。</summary>
        private static void StartGroup(Transform root, string groupName)
        {
            s_currentGroup = new GameObject(groupName).transform;
            s_currentGroup.SetParent(root, false);
        }

        /// <summary>プレハブを (x, y) に置く。プレハブとのつながりは残したまま置く。</summary>
        private static void Add(string prefabPath, float x, float y)
        {
            GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);
            if (asset == null)
            {
                Debug.LogWarning($"[OtsukaStageBuilder] プレハブが見つかりません: {prefabPath}");
                return;
            }

            GameObject part = (GameObject)PrefabUtility.InstantiatePrefab(asset, s_currentGroup.gameObject.scene);
            part.transform.SetParent(s_currentGroup, false);
            part.transform.position = new Vector3(x, y, 0f);
            PrefabUtility.RecordPrefabInstancePropertyModifications(part.transform);
        }
    }
}
