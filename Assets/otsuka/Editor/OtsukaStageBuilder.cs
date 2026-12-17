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
    /// 【ステージ構成】大破した宇宙船内部で、逃げるボスを追いかける横スクロール。プレイ時間の目安は約6分。
    ///   Phase 1 導入・操作習得 … 広くシンプル。雑魚と瓦礫で、射撃と重力反転を覚える。
    ///   Phase 2 ギミック・戦闘 … 床と天井の両方に障害物・敵。空中ゲートや復活落下壁が出てくる。
    ///   Phase 3 ボスの猛攻     … 壁のジグザグ・3段の通路・中段の足場など、組み合わせが一気に増える。
    ///   Phase 4 ボス決戦       … 固定画面のボス部屋。遮蔽物と瓦礫・復活落下壁を使って戦う。
    ///
    /// 【しくみ】
    /// ステージは「区画」（雑魚の群れ・床の壁・空中ゲート…）を左から順に並べて作る。
    /// 区画を置くたびに置き場所（s_cursorX）が右へ進むので、区画を足したり消したりするだけで長さが変わる。
    /// 最後にボス部屋の位置が決まり、それに合わせて床・天井・右の壁・カメラの範囲・ボスのルートも動かす。
    ///
    /// 【調整のしかた】
    /// BuildPhase1〜3 の区画の並びを書き換えて、もう一度メニューを実行する。
    /// 長くしたいなら Open（何もない区間）や区画を足す。難しくしたいなら Zigzag の間隔を狭める、など。
    /// もう一度実行すると、前に組み立てたステージは消して作り直す（Scene で手で動かした分も戻る）。
    ///
    /// 【高さの目安】床の上面 Y = -5.5 / 天井の下面 Y = 5.5 / プレイヤーのスタート X = -15
    /// </summary>
    public static class OtsukaStageBuilder
    {
        // ------------------------------------------------------------
        // ステージの形
        // ------------------------------------------------------------
        private const float CourseStartX = -20f;      // コースの左端（左の壁のすぐ右）
        private const float StageLeftX = -21f;        // ステージの左端（左の壁の外側）
        private const float ArenaWidth = 28f;         // ボス部屋の幅（BossArenaTrigger の範囲と同じ）
        private const float CameraBoundsHalfHeight = 7.8f;

        // ボスが逃げ始める位置（今のシーンのボスの位置）
        private static readonly Vector2 BossStart = new Vector2(-5.5f, 1.8f);

        // ボスが逃げるときに通る地点の高さ（左から順に、交互に変えて上下に揺れながら逃げる）
        private static readonly float[] ChaseWaypointHeights = { 1.8f, 2.5f, 1.0f, 2.5f, 1.2f, 1.8f };

        // ボス戦でボスが動き回る地点（ボス部屋の左端からの距離, 高さ）
        private static readonly Vector2[] BattleWaypointOffsets =
        {
            new Vector2(22f, 2.8f),
            new Vector2(22f, -1.2f),
            new Vector2(15f, 2.8f),
            new Vector2(15f, -1.2f),
        };

        // ------------------------------------------------------------
        // 置く部品と高さ
        // ------------------------------------------------------------

        // 組み立てた部品をまとめる親オブジェクトの名前
        private const string RootName = "OtsukaStage";

        // 共有の組み立て（StagePalette.BuildCourse）で作られるグループの名前。あれば消す
        private static readonly string[] OldCourseGroupNames = { "01 Intro", "02 Flight", "03 Pursuit", "04 Arena" };

        // 使う部品（共有のプレハブ。中身は変えずに、置くだけ）
        private const string GroundEnemy = "Assets/Prefabs/Enemies/GroundAlienEnemy.prefab";
        private const string FlyingEnemy = "Assets/Prefabs/Enemies/FlyingShooterAlien.prefab";
        private const string Debris = "Assets/Prefabs/Gimmicks/ReleasableFallingDebris.prefab";
        private const string RespawnWall = "Assets/Prefabs/Gimmicks/RespawningFallingWall.prefab";
        private const string GatePrefab = "Assets/Prefabs/MapParts/AirGapGate.prefab";
        private const string Cover = "Assets/Prefabs/MapParts/BossCoverBlock.prefab";
        private const string Wall = "Assets/Prefabs/MapParts/WallBlock_1x4.prefab";
        private const string Floor4 = "Assets/Prefabs/MapParts/FloorBlock_4x1.prefab";
        private const string Floor8 = "Assets/Prefabs/MapParts/FloorBlock_8x1.prefab";

        // よく使う高さ（Y 座標）
        private const float OnFloor = -5f;            // 地上敵を床に立たせる高さ
        private const float DebrisOnCeiling = 4.8f;   // 瓦礫（1.2 角）を天井に付ける高さ
        private const float DebrisOnFloor = -4.8f;
        private const float RespawnWallOnCeiling = 4f; // 復活落下壁（高さ 3）を天井に付ける高さ
        private const float WallFromFloor = -3.5f;     // 壁（高さ 4）を床から立てる高さ
        private const float WallFromCeiling = 3.5f;
        private const float CoverOnFloor = -4.2f;      // 遮蔽物（高さ 2.6）を床に置く高さ
        private const float CoverOnCeiling = 4.2f;
        private const float CorridorUpperY = 2.5f;     // 3段の通路の、上と下の仕切りの高さ
        private const float CorridorLowerY = -2.5f;
        private const float Middle = 0f;

        // 区画の中で、最初の部品を置くまでの余白
        private const float SectionMargin = 2f;

        // 今組み立て中のグループと、次の区画を置き始める X 座標
        private static Transform s_currentGroup;
        private static float s_cursorX;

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
                $"今開いているシーン「{scene.name}」を、4フェーズのステージ（約6分）にします。\n\n" +
                "・前のコース（01 Intro 〜 04 Arena）と、前に組み立てたステージは消します\n" +
                "・床・天井・右の壁・カメラの範囲・ボス部屋・ボスのルートを、新しい長さに合わせて動かします\n\n" +
                "組み立てたあとは Ctrl+S で保存してください（Ctrl+Z で取り消せます）。",
                "組み立てる", "やめる");
            if (!shouldBuild)
            {
                return;
            }

            RemoveOldStage();

            GameObject root = new GameObject(RootName);
            Undo.RegisterCreatedObjectUndo(root, "Build Otsuka Stage");

            s_cursorX = CourseStartX;
            float phase1Start = s_cursorX;
            BuildPhase1(root.transform);
            float phase2Start = s_cursorX;
            BuildPhase2(root.transform);
            float phase3Start = s_cursorX;
            BuildPhase3(root.transform);

            // コースの終わりがボス部屋の入り口になる
            float arenaStartX = s_cursorX;
            BuildPhase4(root.transform, arenaStartX);
            ResizeStage(arenaStartX);

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = root;
            Debug.Log($"[OtsukaStageBuilder] 「{scene.name}」に組み立てました。" +
                      $"Phase1 {phase1Start:0}〜{phase2Start:0} / Phase2 {phase2Start:0}〜{phase3Start:0} / " +
                      $"Phase3 {phase3Start:0}〜{arenaStartX:0} / ボス部屋 {arenaStartX:0}〜{arenaStartX + ArenaWidth:0}。" +
                      "Ctrl+S で保存してください。");
        }

        // ============================================================
        // Phase 1｜導入・操作習得
        // 区画の間を広くあけて、1つずつ覚えられるようにする。壁は片側だけ。
        // ============================================================
        private static void BuildPhase1(Transform root)
        {
            StartGroup(root, "Phase1_Intro");

            Open(12f);               // スタート地点（プレイヤーは X -15 あたり）
            Enemies(2);              // 射撃を覚える
            Open(6f);
            FloorWall();             // 重力反転で天井へ
            Open(6f);
            Enemies(2);
            DebrisCombo();           // 瓦礫を撃って落とし、3体まとめて倒す
            Open(6f);
            CeilingWall();           // 反転して床へ戻る
            Open(6f);
            Flyer(Middle);           // 初めての飛行敵
            Open(6f);
            Enemies(3);
            FloorWall();
            Open(8f);
            DebrisCombo();
            Open(6f);
            Flyer(1f);
            CeilingWall();
            Open(6f);
        }

        // ============================================================
        // Phase 2｜ギミック・戦闘
        // 床と天井の両方に障害物。空中ゲート・遮蔽物・復活落下壁が出てくる。
        // ============================================================
        private static void BuildPhase2(Transform root)
        {
            StartGroup(root, "Phase2_Gimmick");

            Gate();                  // 初めての空中ゲート（反転の途中で抜ける）
            Open(4f);
            Enemies(2);
            CeilingWall();
            DebrisCombo();
            Flyer(-2f);
            FloorWall();
            Open(4f);
            CoverOnFloorSection();
            Flyer(3f);
            Gate();
            Open(4f);
            RespawnWallCombo();      // 初めての復活落下壁（撃って落とすと、10秒で戻る）
            CeilingWall();
            FlyerPair();             // 上下から撃ってくる
            Open(4f);
            Zigzag(2, 9f);           // 床・天井の壁が交互に2枚（間隔は広め）
            Enemies(3);
            Gate();
            CoverOnCeilingSection();
            DebrisCombo();
            Open(4f);
            FloorWall();
            Flyer(Middle);
            RespawnWallCombo();
            Gate();
            Open(6f);
        }

        // ============================================================
        // Phase 3｜ボスの猛攻
        // 休む区間をほぼ無くし、ジグザグの間隔を狭め、3段の通路・中段の足場を足す。
        // ============================================================
        private static void BuildPhase3(Transform root)
        {
            StartGroup(root, "Phase3_Rush");

            Zigzag(3, 7f);           // 交互の壁が3枚。間隔が狭い
            FlyerPair();
            DebrisCombo();
            Gate();
            Gate();                  // 空中ゲートの連続
            Corridor(16f);           // 上・中・下の3段に分かれた通路
            FlyerPair();
            RespawnWallCombo();
            Zigzag(4, 6f);           // さらに狭いジグザグが4枚
            MidPlatform();           // 中段の足場（反転の途中で引っかかる）
            FlyerPair();
            Gate();
            Enemies(4);
            CoverOnFloorSection();
            CoverOnCeilingSection();
            Corridor(16f);
            Zigzag(2, 6f);
            RespawnWallCombo();
            Gate();
            FlyerPair();
            Enemies(3);
            Open(6f);                // ボス部屋の前で、ひと息つく
        }

        // ============================================================
        // Phase 4｜ボス決戦（ボス部屋：入り口から 28 メートル）
        // 床と天井に交互に遮蔽物。瓦礫と復活落下壁を落としてボスをダウンさせられる。
        // ============================================================
        private static void BuildPhase4(Transform root, float arenaStartX)
        {
            StartGroup(root, "Phase4_Arena");
            float a = arenaStartX;

            Add(Cover, a + 6f, CoverOnFloor);
            Add(Cover, a + 10f, CoverOnCeiling);
            Add(Cover, a + 18f, CoverOnFloor);
            Add(Cover, a + 22f, CoverOnCeiling);

            Add(Debris, a + 8f, DebrisOnCeiling);
            Add(Debris, a + 20f, DebrisOnFloor);

            // ボスが動き回る2つの列（a+15 と a+22）の間の天井
            Add(RespawnWall, a + 18.5f, RespawnWallOnCeiling);
        }

        // ============================================================
        // 区画（左から順に置いていく部品のまとまり）
        // どの区画も、今の s_cursorX から置き始めて、使った幅だけ s_cursorX を進める。
        // ============================================================

        /// <summary>何も置かない区間（休憩・助走）。</summary>
        private static void Open(float length)
        {
            s_cursorX += length;
        }

        /// <summary>床に雑魚を count 体、1.5 メートルおきに並べる。</summary>
        private static void Enemies(int count)
        {
            const float spacing = 1.5f;
            for (int i = 0; i < count; i++)
            {
                Add(GroundEnemy, s_cursorX + SectionMargin + i * spacing, OnFloor);
            }
            s_cursorX += SectionMargin * 2f + count * spacing;
        }

        /// <summary>床から立つ壁。天井へ反転しないと進めない。</summary>
        private static void FloorWall()
        {
            Add(Wall, s_cursorX + 3f, WallFromFloor);
            s_cursorX += 6f;
        }

        /// <summary>天井から下がる壁。床へ反転しないと進めない。</summary>
        private static void CeilingWall()
        {
            Add(Wall, s_cursorX + 3f, WallFromCeiling);
            s_cursorX += 6f;
        }

        /// <summary>床の雑魚3体と、その真上の天井の瓦礫。撃って落とすとまとめて倒せる。</summary>
        private static void DebrisCombo()
        {
            float center = s_cursorX + 3.5f;
            Add(GroundEnemy, center - 1f, OnFloor);
            Add(GroundEnemy, center, OnFloor);
            Add(GroundEnemy, center + 1f, OnFloor);
            Add(Debris, center, DebrisOnCeiling);
            s_cursorX += 7f;
        }

        /// <summary>床の雑魚3体と、その真上の復活落下壁。天井の道もふさいでいるので、撃って開ける。</summary>
        private static void RespawnWallCombo()
        {
            float center = s_cursorX + 3.5f;
            Add(GroundEnemy, center - 1f, OnFloor);
            Add(GroundEnemy, center, OnFloor);
            Add(GroundEnemy, center + 1f, OnFloor);
            Add(RespawnWall, center, RespawnWallOnCeiling);
            s_cursorX += 7f;
        }

        /// <summary>飛行敵を1体、指定した高さに置く。</summary>
        private static void Flyer(float y)
        {
            Add(FlyingEnemy, s_cursorX + 2.5f, y);
            s_cursorX += 5f;
        }

        /// <summary>飛行敵を上と下に1体ずつ。</summary>
        private static void FlyerPair()
        {
            Add(FlyingEnemy, s_cursorX + 2f, 3f);
            Add(FlyingEnemy, s_cursorX + 4f, -3f);
            s_cursorX += 6f;
        }

        /// <summary>空中ゲート。反転の途中で、真ん中の隙間を抜ける。</summary>
        private static void Gate()
        {
            Add(GatePrefab, s_cursorX + 3.5f, Middle);
            s_cursorX += 7f;
        }

        /// <summary>床の遮蔽物。弾を防げる。床を歩いているときは反転してよける。</summary>
        private static void CoverOnFloorSection()
        {
            Add(Cover, s_cursorX + 2.5f, CoverOnFloor);
            s_cursorX += 5f;
        }

        /// <summary>天井の遮蔽物。</summary>
        private static void CoverOnCeilingSection()
        {
            Add(Cover, s_cursorX + 2.5f, CoverOnCeiling);
            s_cursorX += 5f;
        }

        /// <summary>
        /// 床と天井の壁を交互に count 枚、gap メートルおきに並べる（床から始める）。
        /// gap を小さくするほど、反転を素早く繰り返す必要があって難しくなる。
        /// </summary>
        private static void Zigzag(int count, float gap)
        {
            for (int i = 0; i < count; i++)
            {
                bool isFloorSide = i % 2 == 0;
                Add(Wall, s_cursorX + SectionMargin + i * gap, isFloorSide ? WallFromFloor : WallFromCeiling);
            }
            s_cursorX += SectionMargin + (count - 1) * gap + 4f;
        }

        /// <summary>
        /// 上・中・下の3段に分かれた通路（宇宙船の通路）。length メートル分、8 メートルの床を上下に並べる。
        /// 下の段には雑魚、真ん中には飛行敵を置く。
        /// </summary>
        private static void Corridor(float length)
        {
            const float blockWidth = 8f;
            float start = s_cursorX + SectionMargin;
            int blockCount = Mathf.Max(1, Mathf.RoundToInt(length / blockWidth));

            for (int i = 0; i < blockCount; i++)
            {
                float centerX = start + blockWidth / 2f + i * blockWidth;
                Add(Floor8, centerX, CorridorUpperY);
                Add(Floor8, centerX, CorridorLowerY);
            }

            float corridorCenter = start + blockCount * blockWidth / 2f;
            Add(GroundEnemy, corridorCenter - 2f, OnFloor);
            Add(GroundEnemy, corridorCenter + 2f, OnFloor);
            Add(FlyingEnemy, corridorCenter, Middle);

            s_cursorX = start + blockCount * blockWidth + SectionMargin;
        }

        /// <summary>中段に浮いた足場（4 メートル）。反転の途中で上か下に乗る。</summary>
        private static void MidPlatform()
        {
            Add(Floor4, s_cursorX + 3.5f, Middle);
            s_cursorX += 7f;
        }

        // ============================================================
        // シーンにある物を、ステージの長さに合わせて動かす
        // ============================================================
        private static void ResizeStage(float arenaStartX)
        {
            float arenaEndX = arenaStartX + ArenaWidth;
            float arenaCenterX = arenaStartX + ArenaWidth / 2f;
            float stageRightX = arenaEndX + 1f;

            // 床と天井：左端から右端まで届くように、真ん中に置いて横に伸ばす
            float stageWidth = stageRightX - StageLeftX;
            float stageCenterX = (StageLeftX + stageRightX) / 2f;
            SetPositionX("Floor", stageCenterX);
            SetScaleX("Floor", stageWidth);
            SetPositionX("Ceiling", stageCenterX);
            SetScaleX("Ceiling", stageWidth);

            // 右の壁とボス部屋の入り口の目印
            SetPositionX("RightWall", arenaEndX + 0.5f);
            SetPositionX("BossArena_EntranceMarker", arenaStartX);

            // ボス部屋：入ったらボス戦が始まる範囲と、固定カメラの中心
            SetPositionX("BossArenaTrigger", arenaCenterX);
            SetArenaCameraCenter(arenaCenterX);

            // カメラが動ける範囲
            SetCameraBounds(stageRightX);

            // ボスが逃げるルート：スタートからボス部屋の中まで、同じ間隔で並べる
            float lastChaseX = arenaStartX + BattleWaypointOffsets[0].x - 3f;
            Vector2[] chasePositions = new Vector2[ChaseWaypointHeights.Length];
            for (int i = 0; i < chasePositions.Length; i++)
            {
                float ratio = (float)i / (chasePositions.Length - 1); // 0（スタート）〜 1（ボス部屋）
                chasePositions[i] = new Vector2(Mathf.Lerp(BossStart.x, lastChaseX, ratio), ChaseWaypointHeights[i]);
            }
            SetWaypoints("ChaseWaypoints", chasePositions);

            // ボス戦の巡回地点
            Vector2[] battlePositions = new Vector2[BattleWaypointOffsets.Length];
            for (int i = 0; i < battlePositions.Length; i++)
            {
                battlePositions[i] = new Vector2(arenaStartX + BattleWaypointOffsets[i].x, BattleWaypointOffsets[i].y);
            }
            SetWaypoints("BattleWaypoints", battlePositions);
        }

        /// <summary>ボス部屋の固定カメラの中心（MockBossArenaBridge の Arena Center）を変える。</summary>
        private static void SetArenaCameraCenter(float centerX)
        {
            GameObject trigger = FindOrWarn("BossArenaTrigger");
            if (trigger == null)
            {
                return;
            }

            Component bridge = trigger.GetComponent("MockBossArenaBridge");
            if (bridge == null)
            {
                Debug.LogWarning("[OtsukaStageBuilder] BossArenaTrigger に MockBossArenaBridge がありません。ボス部屋のカメラは動かしませんでした。");
                return;
            }

            SerializedObject so = new SerializedObject(bridge);
            SerializedProperty center = so.FindProperty("_arenaCenter");
            center.vector2Value = new Vector2(centerX, center.vector2Value.y);
            so.ApplyModifiedProperties();
        }

        /// <summary>カメラが動ける範囲（CameraBounds の四角形）を、ステージの長さに合わせる。</summary>
        private static void SetCameraBounds(float stageRightX)
        {
            GameObject bounds = FindOrWarn("CameraBounds");
            if (bounds == null)
            {
                return;
            }

            PolygonCollider2D polygon = bounds.GetComponent<PolygonCollider2D>();
            if (polygon == null)
            {
                return;
            }

            Undo.RecordObject(polygon, "Resize Camera Bounds");
            polygon.pathCount = 1;
            polygon.SetPath(0, new[]
            {
                new Vector2(StageLeftX, -CameraBoundsHalfHeight),
                new Vector2(stageRightX, -CameraBoundsHalfHeight),
                new Vector2(stageRightX, CameraBoundsHalfHeight),
                new Vector2(StageLeftX, CameraBoundsHalfHeight),
            });
        }

        /// <summary>
        /// 地点のグループ（ChaseWaypoints など）の子を、上から順に指定した位置へ動かす。
        /// 子の数が足りないときは、ある分だけ動かす。
        /// </summary>
        private static void SetWaypoints(string groupName, Vector2[] positions)
        {
            GameObject group = FindOrWarn(groupName);
            if (group == null)
            {
                return;
            }

            int count = Mathf.Min(group.transform.childCount, positions.Length);
            for (int i = 0; i < count; i++)
            {
                Transform point = group.transform.GetChild(i);
                Undo.RecordObject(point, "Move Waypoint");
                point.position = new Vector3(positions[i].x, positions[i].y, 0f);
            }

            if (group.transform.childCount != positions.Length)
            {
                Debug.LogWarning($"[OtsukaStageBuilder] {groupName} の地点の数（{group.transform.childCount}）が想定（{positions.Length}）と違います。ある分だけ動かしました。");
            }
        }

        // ============================================================
        // 小さな関数
        // ============================================================

        /// <summary>前に組み立てたステージと、共有の組み立てで作られたグループを消す。</summary>
        private static void RemoveOldStage()
        {
            DestroyIfFound(RootName);
            foreach (string groupName in OldCourseGroupNames)
            {
                DestroyIfFound(groupName);
            }
        }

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

        /// <summary>名前でオブジェクトを探す。見つからなければ警告を出して null を返す。</summary>
        private static GameObject FindOrWarn(string objectName)
        {
            GameObject found = GameObject.Find(objectName);
            if (found == null)
            {
                Debug.LogWarning($"[OtsukaStageBuilder] シーンに「{objectName}」が見つかりません。動かさずに進めます。");
            }
            return found;
        }

        /// <summary>名前でオブジェクトを探し、あれば消す（Ctrl+Z で戻せる）。</summary>
        private static void DestroyIfFound(string objectName)
        {
            GameObject found = GameObject.Find(objectName);
            if (found != null)
            {
                Undo.DestroyObjectImmediate(found);
            }
        }

        /// <summary>オブジェクトの X 座標だけを変える。</summary>
        private static void SetPositionX(string objectName, float x)
        {
            GameObject target = FindOrWarn(objectName);
            if (target == null)
            {
                return;
            }

            Undo.RecordObject(target.transform, "Move Stage Object");
            Vector3 position = target.transform.position;
            target.transform.position = new Vector3(x, position.y, position.z);
        }

        /// <summary>オブジェクトの横の大きさ（Scale の X）だけを変える。</summary>
        private static void SetScaleX(string objectName, float scaleX)
        {
            GameObject target = FindOrWarn(objectName);
            if (target == null)
            {
                return;
            }

            Undo.RecordObject(target.transform, "Resize Stage Object");
            Vector3 scale = target.transform.localScale;
            target.transform.localScale = new Vector3(scaleX, scale.y, scale.z);
        }
    }
}
