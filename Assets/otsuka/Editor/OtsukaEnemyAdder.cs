using System.Collections.Generic;
using GravityGame.Boss;
using GravityGame.Enemies;
using GravityGame.Player;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GravityGame.Editor
{
    /// <summary>
    /// 大塚用：今開いているシーンの、ステージのいろいろな場所に敵を足すメニュー。
    /// （Tools → Otsuka → 敵を増やす）
    ///
    /// 【何をするか】
    /// ステージ全体（スタート地点の近くとボス部屋は除く）から場所をランダムに選び、
    /// 地上敵・飛行敵・突進敵を散らして置く。壁・床・ボス・ギミックなど、敵以外の物は一切動かさない。
    /// 足す敵は、シーンにすでにいる同じ種類の敵を「お手本」にして、その設定（Inspector で変えた値）を写す。
    ///
    /// 【足した敵の置き場所】
    /// 足した敵は、すべて「AddedEnemies」というオブジェクトの下にまとめる。
    /// ・やめたいとき … Hierarchy で AddedEnemies を消せば、元どおり。
    /// ・もう一度実行したとき … 前に足した AddedEnemies を消してから置き直す（増えすぎない）。
    ///
    /// 【置く場所の決め方】
    /// ・カメラが動ける範囲（CameraBounds）の中だけに置く。
    /// ・地上敵・突進敵は、その階の床の上に置く（床が無い穴の上には置かない）。
    /// ・飛行敵は、その階の空中に置く。
    /// ・壁・床・ほかの敵と重なる場所、ほかの敵のすぐ近くには置かない。
    /// </summary>
    public static class OtsukaEnemyAdder
    {
        // 足した敵をまとめる親オブジェクトの名前
        private const string GroupName = "AddedEnemies";

        // 1階ぶんの高さ（OtsukaStageBuilder と同じ）。階の真ん中の Y は 12 の倍数
        private const float FloorHeight = 12f;

        // 床を探す距離（階の真ん中から下へ）。これより下に床が無ければ穴とみなす
        private const float FloorSearchDistance = 6.5f;

        // スタート地点（プレイヤー）の右、この距離までは敵を置かない
        private const float SafeDistanceFromStart = 12f;

        // ほかの敵から、この距離より近くには置かない
        private const float MinDistanceFromEnemies = 2.5f;

        // 飛行敵を置く高さ（階の真ん中からの範囲）
        private const float FlyingMinHeight = -2.5f;
        private const float FlyingMaxHeight = 3f;

        // 種類ごとの割合（地上敵・飛行敵・突進敵の順。合計が 1 になるようにする）
        private const float GroundRatio = 0.5f;
        private const float FlyingRatio = 0.3f;

        // 1体置くのに、場所を何回まで探し直すか
        private const int MaxTriesPerEnemy = 60;

        // 重なりを調べるときに、敵の大きさをこれだけ小さめに見る
        private const float OverlapMargin = 0.2f;

        [MenuItem("Tools/Otsuka/敵を増やす")]
        private static void AddEnemies()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("敵を増やす", "再生を止めてから実行してください。", "OK");
                return;
            }

            Scene scene = SceneManager.GetActiveScene();
            int choice = EditorUtility.DisplayDialogComplex("敵を増やす",
                $"今開いているシーン「{scene.name}」の、ステージのいろいろな場所に敵を足します。\n\n" +
                "・地上敵・飛行敵・突進敵を、ランダムな場所に散らして置きます（敵以外は動かしません）\n" +
                $"・足した敵は「{GroupName}」の下にまとめます。消せば元どおりです\n" +
                $"・前に足した「{GroupName}」があれば、消してから置き直します\n\n" +
                "置いたあとは Ctrl+S で保存してください（Ctrl+Z で取り消せます）。",
                "30体足す", "やめる", "60体足す");
            if (choice == 1)
            {
                return;
            }
            int targetCount = choice == 0 ? 30 : 60;

            RemovePreviousGroup(scene);

            // お手本にする敵（種類ごとに1体）
            GameObject groundTemplate = FindTemplate<EnemyController>(scene);
            GameObject flyingTemplate = FindTemplate<FlyingShooterEnemy>(scene);
            GameObject rushTemplate = FindTemplate<RushStrikerEnemy>(scene);
            if (groundTemplate == null && flyingTemplate == null && rushTemplate == null)
            {
                EditorUtility.DisplayDialog("敵を増やす", "お手本にする敵が、シーンに1体もいません。", "OK");
                return;
            }

            PolygonCollider2D cameraBounds = FindCameraBounds(scene);
            if (cameraBounds == null)
            {
                EditorUtility.DisplayDialog("敵を増やす", "CameraBounds が見つからないので、置く範囲が決められません。", "OK");
                return;
            }

            Bounds area = cameraBounds.bounds;
            float minX = GetStartX(area.min.x) + SafeDistanceFromStart;
            float maxX = GetArenaStartX(area.max.x);
            int minFloor = Mathf.CeilToInt(area.min.y / FloorHeight);
            int maxFloor = Mathf.FloorToInt(area.max.y / FloorHeight);

            GameObject group = new GameObject(GroupName);
            SceneManager.MoveGameObjectToScene(group, scene);
            Undo.RegisterCreatedObjectUndo(group, "Add Enemies");
            Physics2D.SyncTransforms();

            var random = new System.Random();
            int placedCount = 0;
            for (int i = 0; i < targetCount; i++)
            {
                GameObject template = PickTemplate(random, groundTemplate, flyingTemplate, rushTemplate);
                bool isFlying = template == flyingTemplate;

                for (int tries = 0; tries < MaxTriesPerEnemy; tries++)
                {
                    float x = Mathf.Lerp(minX, maxX, (float)random.NextDouble());
                    int floor = random.Next(minFloor, maxFloor + 1);
                    if (TryPlace(template, group.transform, cameraBounds, x, floor * FloorHeight, isFlying, random))
                    {
                        placedCount++;
                        break;
                    }
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = group;
            Debug.Log($"[OtsukaEnemyAdder] 「{scene.name}」の X {minX:0}〜{maxX:0} に、敵を {placedCount} 体置きました" +
                      $"（目標 {targetCount} 体）。Ctrl+S で保存してください。");
        }

        /// <summary>種類の割合に合わせて、お手本を1つ選ぶ。その種類がシーンにいなければ、いる種類から選ぶ。</summary>
        private static GameObject PickTemplate(System.Random random, GameObject ground, GameObject flying, GameObject rush)
        {
            double roll = random.NextDouble();
            GameObject picked = roll < GroundRatio ? ground : roll < GroundRatio + FlyingRatio ? flying : rush;
            if (picked != null)
            {
                return picked;
            }
            return ground != null ? ground : flying != null ? flying : rush;
        }

        /// <summary>(x, 階の真ん中の高さ) のあたりに、敵を1体置いてみる。置けたら true。</summary>
        private static bool TryPlace(GameObject template, Transform parent, PolygonCollider2D cameraBounds,
            float x, float floorCenterY, bool isFlying, System.Random random)
        {
            Bounds bounds = GetColliderBounds(template);
            Vector2 pivotToCenter = (Vector2)bounds.center - (Vector2)template.transform.position;

            Vector2 center;
            if (isFlying)
            {
                float height = Mathf.Lerp(FlyingMinHeight, FlyingMaxHeight, (float)random.NextDouble());
                center = new Vector2(x, floorCenterY + height);
            }
            else
            {
                // 階の真ん中から下へ床を探し、その上に立たせる
                if (!TryFindFloor(new Vector2(x, floorCenterY), out float floorY))
                {
                    return false;
                }
                center = new Vector2(x, floorY + bounds.extents.y + 0.05f);
            }

            if (!cameraBounds.OverlapPoint(center) || IsBlocked(center, bounds.size) || IsNearEnemy(center))
            {
                return false;
            }

            CreateCopy(template, parent, center - pivotToCenter);
            Physics2D.SyncTransforms(); // 次の敵を置くときに、今置いた敵との重なりも調べられるように
            return true;
        }

        /// <summary>start から下へ地形（トリガー以外）を探し、見つかればその上面の Y を返す。</summary>
        private static bool TryFindFloor(Vector2 start, out float floorY)
        {
            floorY = 0f;
            RaycastHit2D[] hits = Physics2D.RaycastAll(start, Vector2.down, FloorSearchDistance);
            foreach (RaycastHit2D hit in hits)
            {
                if (hit.collider.isTrigger || IsEnemy(hit.collider))
                {
                    continue;
                }
                floorY = hit.point.y;
                return true;
            }
            return false;
        }

        /// <summary>お手本と同じプレハブ・同じ設定で敵を作り、position に置く。</summary>
        private static void CreateCopy(GameObject template, Transform parent, Vector2 position)
        {
            GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(template);
            GameObject copy = (GameObject)PrefabUtility.InstantiatePrefab(source, parent.gameObject.scene);
            Undo.RegisterCreatedObjectUndo(copy, "Add Enemy");

            // お手本の Inspector での変更（HP・名前・大きさなど）を、そのまま写す
            PropertyModification[] modifications = PrefabUtility.GetPropertyModifications(template);
            if (modifications != null)
            {
                PrefabUtility.SetPropertyModifications(copy, modifications);
            }

            copy.transform.SetParent(parent, true);
            copy.transform.position = new Vector3(position.x, position.y, template.transform.position.z);
            PrefabUtility.RecordPrefabInstancePropertyModifications(copy.transform);
        }

        // ============================================================
        // シーンから探す
        // ============================================================

        /// <summary>前に足した敵のまとまり（AddedEnemies）があれば消す。</summary>
        private static void RemovePreviousGroup(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.name == GroupName)
                {
                    Undo.DestroyObjectImmediate(root);
                }
            }
        }

        /// <summary>種類 T の敵を1体探し、そのプレハブのいちばん近い根元を返す。いなければ null。</summary>
        private static GameObject FindTemplate<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (T enemy in root.GetComponentsInChildren<T>(false))
                {
                    GameObject instanceRoot = PrefabUtility.GetNearestPrefabInstanceRoot(enemy.gameObject);
                    if (instanceRoot != null)
                    {
                        return instanceRoot;
                    }
                }
            }
            return null;
        }

        /// <summary>カメラが動ける範囲（CameraBounds の当たり判定）を探す。</summary>
        private static PolygonCollider2D FindCameraBounds(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name == "CameraBounds")
                    {
                        return child.GetComponent<PolygonCollider2D>();
                    }
                }
            }
            return null;
        }

        /// <summary>プレイヤーのいちばん左の X（スタート地点）。プレイヤーがいなければ fallback。</summary>
        private static float GetStartX(float fallback)
        {
            PlayerController[] players = Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
            if (players.Length == 0)
            {
                return fallback;
            }

            float startX = float.PositiveInfinity;
            foreach (PlayerController player in players)
            {
                startX = Mathf.Min(startX, player.transform.position.x);
            }
            return startX;
        }

        /// <summary>ボス部屋の左端の X。ボス部屋より右には置かない。見つからなければ fallback。</summary>
        private static float GetArenaStartX(float fallback)
        {
            BossArenaTrigger arena = Object.FindFirstObjectByType<BossArenaTrigger>();
            Collider2D arenaCollider = arena != null ? arena.GetComponent<Collider2D>() : null;
            return arenaCollider != null ? arenaCollider.bounds.min.x - 2f : fallback;
        }

        // ============================================================
        // 当たり判定の小さな関数
        // ============================================================

        /// <summary>敵の当たり判定（トリガー以外）をまとめた大きさを返す。無ければ 1×1。</summary>
        private static Bounds GetColliderBounds(GameObject enemy)
        {
            bool hasBounds = false;
            Bounds bounds = new Bounds(enemy.transform.position, Vector3.one);
            foreach (Collider2D collider in enemy.GetComponentsInChildren<Collider2D>())
            {
                if (collider.isTrigger)
                {
                    continue;
                }
                if (!hasBounds)
                {
                    bounds = collider.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(collider.bounds);
                }
            }
            return bounds;
        }

        /// <summary>その場所に、壁・床・ほかの敵など（トリガー以外の当たり判定）があれば true。</summary>
        private static bool IsBlocked(Vector2 center, Vector2 size)
        {
            // 床にぴったり立たせるので、少し小さめに見る（床に触れているだけでは「重なり」にしない）
            Vector2 checkSize = Vector2.Max(size - Vector2.one * OverlapMargin, Vector2.one * 0.1f);
            foreach (Collider2D hit in Physics2D.OverlapBoxAll(center, checkSize, 0f))
            {
                if (!hit.isTrigger)
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>近くに敵がいれば true（敵が固まりすぎないように）。</summary>
        private static bool IsNearEnemy(Vector2 center)
        {
            foreach (Collider2D hit in Physics2D.OverlapCircleAll(center, MinDistanceFromEnemies))
            {
                if (IsEnemy(hit))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool IsEnemy(Collider2D collider)
        {
            return collider.GetComponentInParent<EnemyController>() != null ||
                   collider.GetComponentInParent<FlyingShooterEnemy>() != null ||
                   collider.GetComponentInParent<RushStrikerEnemy>() != null ||
                   collider.GetComponentInParent<SwarmSerpentEnemy>() != null ||
                   collider.GetComponentInParent<BossController>() != null;
        }
    }
}
