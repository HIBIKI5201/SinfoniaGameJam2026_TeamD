using System.Collections.Generic;
using GravityGame.Boss;
using GravityGame.CameraControl;
using GravityGame.Core;
using GravityGame.Data;
using GravityGame.Enemies;
using GravityGame.Feedback;
using GravityGame.Gimmicks;
using GravityGame.Gravity;
using GravityGame.Input;
using GravityGame.Mock;
using GravityGame.Player;
using GravityGame.UI;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace GravityGame.Editor
{
    /// <summary>
    /// テストプレイ用のシーン（MockPlayScene）を自動で組み立てるエディター拡張。
    /// メニューの「GravityGame → Build Mock Play Scene」から実行する。
    /// 何度実行しても、同じ内容のシーンを作り直す（シーンは上書きされる）。
    ///
    /// 流れ：タイトル → 追跡（逃げるボスを追う）→ ボス戦（ボス部屋）→ クリア / ゲームオーバー
    /// </summary>
    public static class MockSceneBuilder
    {
        // ---- 保存先 ----
        private const string ConfigFolder = "Assets/ScriptableObjects/Mock";
        private const string PrefabFolder = "Assets/Prefabs/Mock";
        private const string SceneFolder = "Assets/Scenes";

        private const string GravityConfigPath = ConfigFolder + "/MockGravityConfig.asset";
        private const string PlayerConfigPath = ConfigFolder + "/MockPlayerConfig.asset";
        private const string GimmickConfigPath = ConfigFolder + "/MockGimmickConfig.asset";
        private const string EnemyConfigPath = ConfigFolder + "/MockEnemyConfig.asset";
        private const string BossConfigPath = ConfigFolder + "/MockBossConfig.asset";

        private const string BulletPrefabPath = PrefabFolder + "/PlayerBulletMock.prefab";
        private const string EnemyPrefabPath = PrefabFolder + "/EnemyMock.prefab";
        private const string DebrisPrefabPath = PrefabFolder + "/GravityDebrisMock.prefab";
        private const string BossProjectilePrefabPath = PrefabFolder + "/BossProjectileMock.prefab";
        private const string AuraMaterialPath = PrefabFolder + "/MockAuraParticle.mat";
        private const string NoFrictionPath = PrefabFolder + "/MockNoFriction.physicsMaterial2D";

        private const string ScenePath = SceneFolder + "/MockPlayScene.unity";

        // 1P・2P のキー割り当てを書いた Input Actions アセット
        private const string InputActionsPath = "Assets/Settings/InputSystem_Actions.inputactions";

        // ---- Unity に入っている 2D 用の図形の画像 ----
        private const string SquareSpritePath =
            "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Square.png";
        private const string CircleSpritePath =
            "Packages/com.unity.2d.sprite/Editor/ObjectMenuCreation/DefaultAssets/Textures/v2/Circle.png";

        // ---- レイヤー（ProjectSettings を変えずに、Unity に最初からあるレイヤーだけを使う） ----
        // 地形・ギミック・敵・ボスは Default（0番）。
        private const int DefaultLayerMask = 1 << 0;

        // プレイヤーは Ignore Raycast（2番）。
        // ・ギミックの押し潰し（_crushTargetLayers = Default）でプレイヤーが一撃で倒れない
        // ・プレイヤーの接地判定（_groundLayers = Default）で、もう1人を地面と間違えない
        // ・PlayerBullet は「撃った人と同じレイヤー（Default 以外）」を無視するので、味方に当たらない
        private const int PlayerLayer = 2;

        // ---- 色 ----
        private static readonly Color StageColor = new Color(0.22f, 0.26f, 0.33f);
        private static readonly Color BackgroundColor = new Color(0.07f, 0.09f, 0.15f);
        private static readonly Color Player1Color = Color.cyan;
        private static readonly Color Player2Color = new Color(1f, 0.55f, 0.1f);
        private static readonly Color EnemyColor = new Color(0.95f, 0.2f, 0.25f);
        private static readonly Color CrateColor = new Color(1f, 0.8f, 0.15f);
        private static readonly Color WallColor = new Color(0.85f, 0.42f, 0.32f);
        private static readonly Color DebrisColor = new Color(0.55f, 0.45f, 0.95f);
        private static readonly Color BulletColor = new Color(1f, 1f, 0.3f);
        private static readonly Color AuraColor = new Color(0.5f, 0.9f, 1f, 0.8f);
        private static readonly Color BossColor = new Color(0.75f, 0.15f, 0.85f);
        private static readonly Color BossEyeColor = new Color(1f, 1f, 0.6f);
        private static readonly Color BossProjectileColor = new Color(1f, 0.3f, 0.75f);
        private static readonly Color ArenaMarkerColor = new Color(1f, 0.3f, 0.8f, 0.35f);

        // ---- 描画の順番（大きいほど手前） ----
        private const int StageOrder = 0;
        private const int AuraOrder = 1;
        private const int GimmickOrder = 2;
        private const int EnemyOrder = 3;
        private const int PlayerOrder = 4;
        private const int BossOrder = 4;
        private const int BulletOrder = 6;

        // 組み立て中に使う素材（BuildMockPlayScene の最初で読み込む）
        private static Sprite s_squareSprite;
        private static Sprite s_circleSprite;
        private static Material s_spriteMaterial;
        private static Material s_auraMaterial;
        private static PhysicsMaterial2D s_noFrictionMaterial;
        private static GimmickConfig s_gimmickConfig;
        private static InputActionAsset s_inputActions;

        // 設定アセットに値を入れた項目の名前（入れ忘れのチェックに使う）
        private static readonly HashSet<string> s_writtenPropertyNames = new HashSet<string>();

        [MenuItem("GravityGame/Build Mock Play Scene")]
        public static void BuildMockPlayScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("プレイ中はシーンを作れません。プレイを止めてからもう一度実行してください。");
                return;
            }

            // 今開いているシーンに未保存の変更があれば、保存するか聞く（キャンセルなら中止）
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                Debug.Log("Mock シーンの作成をキャンセルしました。");
                return;
            }

            // ---- 1. 新しい空のシーン ----
            // 先にシーンを作る。NewScene は使っていないアセットをメモリから外すので、
            // 後から作ると、下で読み込んだ設定やプレハブへの参照が切れてしまう。
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // ---- 2. フォルダ ----
            CreateFolderIfMissing(ConfigFolder);
            CreateFolderIfMissing(PrefabFolder);
            CreateFolderIfMissing(SceneFolder);

            // ---- 3. 調整値（ScriptableObject） ----
            // 毎回すべての項目にテスト用の値を入れ直す（項目名が変わっても、古い値や初期値が残らないようにする）
            GravityConfig gravityConfig = BuildGravityConfig();
            PlayerConfig playerConfig = BuildPlayerConfig();
            s_gimmickConfig = BuildGimmickConfig();
            EnemyConfig enemyConfig = BuildEnemyConfig();
            BossConfig bossConfig = BuildBossConfig();

            // ---- 4. 見た目の素材 ----
            LoadVisualAssets();

            // ---- 5. プレハブ（弾・敵・瓦礫・ボスの弾） ----
            PlayerBullet bulletPrefab = BuildBulletPrefab();
            EnemyController enemyPrefab = BuildEnemyPrefab(enemyConfig);
            GravityDebris debrisPrefab = BuildDebrisPrefab();
            BossProjectile bossProjectilePrefab = BuildBossProjectilePrefab();

            // ---- 6. ステージ ----
            BuildStage();

            // ---- 7. プレイヤー ----
            PlayerController player1 = BuildPlayer("Player1", PlayerId.Player1, new Vector3(-15f, -4.3f, 0f),
                Player1Color, playerConfig, bulletPrefab);
            PlayerController player2 = BuildPlayer("Player2", PlayerId.Player2, new Vector3(-12.5f, -4.3f, 0f),
                Player2Color, playerConfig, bulletPrefab);

            // 2人をつなぐ紐（離れすぎると引き戻す。壁は貫通する）
            BuildPlayerTether(player1, player2);

            // ---- 8. ギミックと敵 ----
            Transform gimmickParent = new GameObject("Gimmicks").transform;
            Transform enemyParent = new GameObject("Enemies").transform;

            // 敵は Dynamic で重力を受けるので、床（Y = -5.0）か足場の上に置く
            // エリア1：箱を落として床の敵を潰す
            GravityCrate crate1 = BuildGimmick<GravityCrate>("GravityCrate_1", gimmickParent,
                new Vector3(-2.5f, -4.4f, 0f), new Vector2(2.0f, 2.0f), CrateColor, 3f);
            PlaceEnemy(enemyPrefab, "Enemy_A1_Floor_1", enemyParent, new Vector3(-0.2f, -5.0f, 0f));
            PlaceEnemy(enemyPrefab, "Enemy_A1_Floor_2", enemyParent, new Vector3(1.2f, -5.0f, 0f));

            // エリア1：床の敵2体の上に乗った箱。重力↑で天井へ上がり、重力↓で落ちてきて2体まとめて潰す
            GravityCrate crate2 = BuildGimmick<GravityCrate>("GravityCrate_2", gimmickParent,
                new Vector3(3.2f, -3.5f, 0f), new Vector2(1.8f, 1.8f), CrateColor, 3f);
            PlaceEnemy(enemyPrefab, "Enemy_A1_Floor_3", enemyParent, new Vector3(2.6f, -5.0f, 0f));
            PlaceEnemy(enemyPrefab, "Enemy_A1_Floor_4", enemyParent, new Vector3(3.8f, -5.0f, 0f));

            // エリア2：崩れる壁を撃って壊し、下の敵に落とす
            BuildGimmick<BreakableWall>("BreakableWall_1", gimmickParent,
                new Vector3(11f, -0.2f, 0f), new Vector2(1.6f, 4.2f), WallColor, 1f);
            PlaceEnemy(enemyPrefab, "Enemy_A2_Floor_1", enemyParent, new Vector3(10.4f, -5.0f, 0f));
            PlaceEnemy(enemyPrefab, "Enemy_A2_Floor_2", enemyParent, new Vector3(11.6f, -5.0f, 0f));

            // エリア3：箱と瓦礫でまとめて潰す。奥では敵が湧き続ける
            GravityCrate crate3 = BuildGimmick<GravityCrate>("GravityCrate_3", gimmickParent,
                new Vector3(24f, -4.4f, 0f), new Vector2(2.2f, 2.2f), CrateColor, 3f);
            GravityDebris debris1 = BuildGimmick<GravityDebris>("GravityDebris_1", gimmickParent,
                new Vector3(28.5f, -4.6f, 0f), new Vector2(1.4f, 1.4f), DebrisColor, 1f);
            // テスト中に消えないように、寿命をオフにする
            SerializedObject debris1So = new SerializedObject(debris1);
            SetBool(debris1So, "_shouldUseLifeTime", false);
            debris1So.ApplyModifiedPropertiesWithoutUndo();
            PlaceEnemy(enemyPrefab, "Enemy_A3_Floor_1", enemyParent, new Vector3(26.2f, -5.0f, 0f));
            PlaceEnemy(enemyPrefab, "Enemy_A3_Floor_2", enemyParent, new Vector3(30.2f, -5.0f, 0f));
            BuildEnemySpawner(enemyPrefab);

            // ボス部屋（エリア4）：入ってすぐ使える箱
            GravityCrate bossCrate = BuildGimmick<GravityCrate>("GravityCrate_Boss", gimmickParent,
                new Vector3(56f, -4.4f, 0f), new Vector2(2.0f, 2.0f), CrateColor, 3f);

            // ---- 9. ボス ----
            BossController boss = BuildBoss(bossConfig, enemyPrefab, debrisPrefab, bossProjectilePrefab,
                out SpriteRenderer bossBodyRenderer);

            // ---- 10. カメラ ----
            CoopCameraController coopCamera = BuildCamera(player1, player2);

            // ---- 11. ボス部屋の入口 ----
            BuildBossArenaTrigger(boss, coopCamera, bossBodyRenderer);

            // ---- 12. マネージャーと HUD ----
            GravityCrate[] crates = { crate1, crate2, crate3, bossCrate };
            BuildManagers(gravityConfig, player1, player2, boss, crates);

            // ---- 13. 保存 ----
            AssetDatabase.SaveAssets();
            bool isSaved = EditorSceneManager.SaveScene(scene, ScenePath);

            Debug.Log(
                "[MockSceneBuilder] Mock シーンを作りました。\n" +
                $"  シーン: {ScenePath}（保存{(isSaved ? "成功" : "失敗")}）\n" +
                $"  設定: {ConfigFolder} に Gravity / Player / Gimmick / Enemy / Boss の5つ\n" +
                $"  プレハブ: {BulletPrefabPath}, {EnemyPrefabPath}, {DebrisPrefabPath}, {BossProjectilePrefabPath}\n" +
                $"  プレイヤー 2人 / 箱 {crates.Length}個 / 瓦礫 1個 / 崩れる壁 1枚 / 敵 8体 + スポナー / ボス 1体\n" +
                "  ▶ Play → Space / Enter でスタート。R キーでリセット。");
        }

        // =====================================================================
        // 準備
        // =====================================================================

        /// <summary>フォルダが無ければ、親フォルダから順番に作る。</summary>
        private static void CreateFolderIfMissing(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath))
            {
                return;
            }

            string parent = System.IO.Path.GetDirectoryName(folderPath).Replace('\\', '/');
            string folderName = System.IO.Path.GetFileName(folderPath);
            CreateFolderIfMissing(parent);
            AssetDatabase.CreateFolder(parent, folderName);
        }

        /// <summary>アセットを読み込む。無ければ新しく作る。</summary>
        private static T LoadOrCreateAsset<T>(string path) where T : ScriptableObject
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }
            return asset;
        }

        /// <summary>重力の設定を作り、テスト用の値をすべての項目に入れる。</summary>
        private static GravityConfig BuildGravityConfig()
        {
            GravityConfig config = LoadOrCreateAsset<GravityConfig>(GravityConfigPath);
            SerializedObject so = BeginConfig(config);
            SetFloat(so, "_gravityStrength", 12f);
            SetFloat(so, "_maxFallSpeed", 14f);
            SetFloat(so, "_flipCooldown", 1.0f);
            SetFloat(so, "_flipImpulse", 2.0f);
            EndConfig(so);
            return config;
        }

        /// <summary>プレイヤーの設定を作り、テスト用の値をすべての項目に入れる。</summary>
        private static PlayerConfig BuildPlayerConfig()
        {
            PlayerConfig config = LoadOrCreateAsset<PlayerConfig>(PlayerConfigPath);
            SerializedObject so = BeginConfig(config);
            SetFloat(so, "_moveSpeed", 7.0f);
            SetFloat(so, "_airControlRate", 0.85f);
            SetFloat(so, "_jumpForce", 9.5f);
            SetFloat(so, "_groundCheckDistance", 0.15f);
            SetInt(so, "_maxHp", 5);
            SetFloat(so, "_invincibleDuration", 1.0f);
            SetFloat(so, "_normalFireInterval", 0.25f);
            SetFloat(so, "_normalBulletSpeed", 16.0f);
            SetInt(so, "_normalDamage", 1);
            SetFloat(so, "_chargeRequiredTime", 0.8f);
            SetFloat(so, "_chargeBulletSpeed", 20.0f);
            SetInt(so, "_chargeDamage", 4);
            SetFloat(so, "_chargeBulletScale", 1.8f);
            EndConfig(so);
            return config;
        }

        /// <summary>ギミックの設定を作り、テスト用の値をすべての項目に入れる。</summary>
        private static GimmickConfig BuildGimmickConfig()
        {
            GimmickConfig config = LoadOrCreateAsset<GimmickConfig>(GimmickConfigPath);
            SerializedObject so = BeginConfig(config);
            SetFloat(so, "_gravityMultiplier", 1.25f);
            // 短い距離の落下でも押し潰せるように、本番の初期値（4.5）より少しだけゆるくする
            SetFloat(so, "_crushMinSpeed", 3.5f);
            SetInt(so, "_crushDamage", 999);
            SetFloat(so, "_crushKnockback", 8.0f);
            SetInt(so, "_breakableWallMaxHp", 3);
            SetFloat(so, "_debrisLifeTime", 12.0f);
            EndConfig(so);
            return config;
        }

        /// <summary>敵の設定を作り、テスト用の値をすべての項目に入れる。</summary>
        private static EnemyConfig BuildEnemyConfig()
        {
            EnemyConfig config = LoadOrCreateAsset<EnemyConfig>(EnemyConfigPath);
            SerializedObject so = BeginConfig(config);
            SetInt(so, "_maxHp", 3);
            SetFloat(so, "_moveSpeed", 2.0f);
            SetFloat(so, "_gravityMultiplier", 1.0f);
            SetFloat(so, "_patrolDistance", 3.0f);
            SetFloat(so, "_wallCheckDistance", 0.6f);
            SetInt(so, "_contactDamage", 1);
            SetFloat(so, "_contactKnockback", 6.0f);
            SetFloat(so, "_crushFlySpeed", 14.0f);
            SetFloat(so, "_crushSpinSpeed", 720.0f);
            SetFloat(so, "_crushDestroyDelay", 0.6f);
            EndConfig(so);
            return config;
        }

        /// <summary>ボスの設定を作り、テスト用の値をすべての項目に入れる。</summary>
        private static BossConfig BuildBossConfig()
        {
            BossConfig config = LoadOrCreateAsset<BossConfig>(BossConfigPath);
            SerializedObject so = BeginConfig(config);
            SetInt(so, "_maxHp", 36);
            SetFloat(so, "_chaseMoveSpeed", 3.0f);
            SetFloat(so, "_bossLostTimeout", 8.0f);
            SetFloat(so, "_spawnInterval", 4.5f);
            SetFloat(so, "_attackInterval", 2.2f);
            EndConfig(so);
            return config;
        }

        /// <summary>図形の画像・マテリアルなど、見た目に使う素材を読み込む（無ければ作る）。</summary>
        private static void LoadVisualAssets()
        {
            // 2D Sprite パッケージの図形を使う。入っていなければ、Unity 内蔵の UI 用画像で代用する
            s_squareSprite = AssetDatabase.LoadAssetAtPath<Sprite>(SquareSpritePath);
            if (s_squareSprite == null)
            {
                s_squareSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            }

            s_circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>(CircleSpritePath);
            if (s_circleSprite == null)
            {
                s_circleSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            }
            if (s_circleSprite == null)
            {
                s_circleSprite = s_squareSprite;
            }

            // スプライト用の光の影響を受けないマテリアル（ライトが無くてもはっきり見える）
            s_spriteMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Sprites-Default.mat");

            // 重力オーラのパーティクル用マテリアル
            s_auraMaterial = AssetDatabase.LoadAssetAtPath<Material>(AuraMaterialPath);
            if (s_auraMaterial == null)
            {
                Shader shader = Shader.Find("Sprites/Default");
                if (shader != null)
                {
                    s_auraMaterial = new Material(shader);
                    if (s_circleSprite != null)
                    {
                        s_auraMaterial.mainTexture = s_circleSprite.texture; // 丸い粒にする
                    }
                    AssetDatabase.CreateAsset(s_auraMaterial, AuraMaterialPath);
                }
                else
                {
                    s_auraMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
                }
            }

            // プレイヤー用の摩擦ゼロの物理マテリアル（空中で壁に張り付かないようにする）
            s_noFrictionMaterial = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(NoFrictionPath);
            if (s_noFrictionMaterial == null)
            {
                s_noFrictionMaterial = new PhysicsMaterial2D("MockNoFriction");
                s_noFrictionMaterial.friction = 0f;
                s_noFrictionMaterial.bounciness = 0f;
                AssetDatabase.CreateAsset(s_noFrictionMaterial, NoFrictionPath);
            }

            // 1P・2P の入力に使う Input Actions アセット
            s_inputActions = AssetDatabase.LoadAssetAtPath<InputActionAsset>(InputActionsPath);
        }

        // =====================================================================
        // 見た目の部品
        // =====================================================================

        /// <summary>
        /// スプライトを表示するオブジェクトを作る。
        /// 画像の元の大きさに関係なく、ワールドでちょうど size の大きさになるよう Scale を合わせる。
        /// </summary>
        private static GameObject CreateSpriteObject(string name, Transform parent, Vector3 localPosition,
            Vector2 size, Color color, Sprite sprite, int sortingOrder)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;

            SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;
            spriteRenderer.color = color;
            spriteRenderer.sortingOrder = sortingOrder;
            if (s_spriteMaterial != null)
            {
                spriteRenderer.sharedMaterial = s_spriteMaterial;
            }

            Vector2 spriteSize = GetSpriteSize(sprite);
            go.transform.localScale = new Vector3(size.x / spriteSize.x, size.y / spriteSize.y, 1f);
            return go;
        }

        /// <summary>スプライトの元の大きさ（ワールド単位）。読めなければ 1x1。</summary>
        private static Vector2 GetSpriteSize(Sprite sprite)
        {
            if (sprite == null || sprite.bounds.size.x <= 0f || sprite.bounds.size.y <= 0f)
            {
                return Vector2.one;
            }
            return sprite.bounds.size;
        }

        /// <summary>オブジェクトと、その子どもすべてのレイヤーを変える。</summary>
        private static void SetLayerRecursively(GameObject target, int layer)
        {
            target.layer = layer;
            foreach (Transform child in target.transform)
            {
                SetLayerRecursively(child.gameObject, layer);
            }
        }

        // =====================================================================
        // プレハブ
        // =====================================================================

        /// <summary>
        /// 丸い弾の見た目と当たり判定を作る（プレイヤーの弾とボスの弾で共通）。
        /// 当たり判定はトリガーにする。
        /// </summary>
        private static GameObject CreateRoundProjectileObject(string name, Color color, float diameter)
        {
            GameObject go = new GameObject(name);

            SpriteRenderer spriteRenderer = go.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = s_circleSprite;
            spriteRenderer.color = color;
            spriteRenderer.sortingOrder = BulletOrder;
            if (s_spriteMaterial != null)
            {
                spriteRenderer.sharedMaterial = s_spriteMaterial;
            }

            // 見た目の直径が diameter になるように Scale を決める
            Vector2 spriteSize = GetSpriteSize(s_circleSprite);
            float scale = diameter / spriteSize.x;
            go.transform.localScale = new Vector3(scale, scale, 1f);

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            // 半径は「画像の大きさ × 0.4」（Circle 画像なら 0.4）
            CircleCollider2D circle = go.AddComponent<CircleCollider2D>();
            circle.isTrigger = true;
            circle.radius = 0.4f * spriteSize.x;

            return go;
        }

        /// <summary>プレイヤーの弾のプレハブを作る（すでにあれば上書きする）。</summary>
        private static PlayerBullet BuildBulletPrefab()
        {
            GameObject go = CreateRoundProjectileObject("PlayerBulletMock", BulletColor, 0.35f);

            PlayerBullet bullet = go.AddComponent<PlayerBullet>();
            SerializedObject so = new SerializedObject(bullet);
            SetLayerMask(so, "_groundLayers", DefaultLayerMask);
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, BulletPrefabPath);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<PlayerBullet>();
        }

        /// <summary>ボスの弾のプレハブを作る（すでにあれば上書きする）。</summary>
        private static BossProjectile BuildBossProjectilePrefab()
        {
            GameObject go = CreateRoundProjectileObject("BossProjectileMock", BossProjectileColor, 0.5f);

            BossProjectile projectile = go.AddComponent<BossProjectile>();
            SerializedObject so = new SerializedObject(projectile);
            SetLayerMask(so, "_groundLayers", DefaultLayerMask);
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, BossProjectilePrefabPath);
            Object.DestroyImmediate(go);
            return prefab.GetComponent<BossProjectile>();
        }

        /// <summary>
        /// 雑魚敵のプレハブを作る（すでにあれば上書きする）。
        /// 構成：EnemyMock（物理・動き）→ VisualRoot（向きと上下で反転する）→ Body / FacingMarker
        /// </summary>
        private static EnemyController BuildEnemyPrefab(EnemyConfig enemyConfig)
        {
            GameObject root = new GameObject("EnemyMock");

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Dynamic;
            rb.gravityScale = 0f; // 重力は GravityBody2D がかける
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.9f, 0.9f);

            root.AddComponent<GravityBody2D>();
            EnemyController enemy = root.AddComponent<EnemyController>();

            // 見た目（EnemyController がこの Scale をひっくり返して、向きと上下を表す）
            Transform visualRoot = new GameObject("VisualRoot").transform;
            visualRoot.SetParent(root.transform, false);
            CreateSpriteObject("Body", visualRoot, Vector3.zero, new Vector2(0.9f, 0.9f), EnemyColor, s_squareSprite,
                EnemyOrder);
            CreateSpriteObject("FacingMarker", visualRoot, new Vector3(0.3f, 0.2f, 0f), new Vector2(0.25f, 0.2f),
                Color.white, s_squareSprite, EnemyOrder + 1);

            SerializedObject so = new SerializedObject(enemy);
            SetObject(so, "_config", enemyConfig);
            SetLayerMask(so, "_groundLayers", DefaultLayerMask);
            SetObject(so, "_visualRoot", visualRoot);
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, EnemyPrefabPath);
            Object.DestroyImmediate(root);
            return prefab.GetComponent<EnemyController>();
        }

        /// <summary>ボスが降らせる瓦礫のプレハブを作る（すでにあれば上書きする）。</summary>
        private static GravityDebris BuildDebrisPrefab()
        {
            GravityDebris debris = BuildGimmick<GravityDebris>("GravityDebrisMock", null, Vector3.zero,
                new Vector2(1.2f, 1.2f), DebrisColor, 1.2f);

            // ボスがたくさん出すので、時間がたったら消えるようにする
            SerializedObject so = new SerializedObject(debris);
            SetBool(so, "_shouldUseLifeTime", true);
            so.ApplyModifiedPropertiesWithoutUndo();

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(debris.gameObject, DebrisPrefabPath);
            Object.DestroyImmediate(debris.gameObject);
            return prefab.GetComponent<GravityDebris>();
        }

        // =====================================================================
        // ステージ
        // =====================================================================

        /// <summary>
        /// 床・天井・壁・足場を作る。
        /// 1本のつながったステージ：X = -20 〜 +72（追跡エリア -20 〜 +42、ボス部屋 +44 〜 +72）。
        /// </summary>
        private static void BuildStage()
        {
            Transform stage = new GameObject("Stage").transform;

            // 外枠（床の上面 Y = -5.5、天井の下面 Y = +5.5）
            CreateBlock("Floor", stage, new Vector3(26f, -6f, 0f), new Vector2(96f, 1f));
            CreateBlock("Ceiling", stage, new Vector3(26f, 6f, 0f), new Vector2(96f, 1f));
            CreateBlock("LeftWall", stage, new Vector3(-20.5f, 0f, 0f), new Vector2(1f, 13f));
            CreateBlock("RightWall", stage, new Vector3(72.5f, 0f, 0f), new Vector2(1f, 13f));

            // 追跡エリアの足場（床からジャンプで届く高さにしてある）
            CreateBlock("MidPlatform", stage, new Vector3(-9f, -2.4f, 0f), new Vector2(4f, 0.6f));
            CreateBlock("Platform_A2", stage, new Vector3(6f, -2.4f, 0f), new Vector2(4f, 0.6f));
            CreateBlock("UpperLedge", stage, new Vector3(11f, 2.8f, 0f), new Vector2(3f, 0.6f));
            CreateBlock("Platform_A3", stage, new Vector3(18f, -2.4f, 0f), new Vector2(4f, 0.6f));
            CreateBlock("Platform_PreBoss", stage, new Vector3(37f, -2.4f, 0f), new Vector2(4f, 0.6f));

            // ボス部屋の足場
            CreateBlock("BossArena_Platform_L", stage, new Vector3(51f, -2.2f, 0f), new Vector2(4f, 0.6f));
            CreateBlock("BossArena_Platform_R", stage, new Vector3(64f, -2.2f, 0f), new Vector2(4f, 0.6f));

            // ボス部屋の入口の目印（当たり判定なし。見た目だけの半透明の線）
            CreateSpriteObject("BossArena_EntranceMarker", stage, new Vector3(44f, 0f, 0f), new Vector2(0.25f, 11f),
                ArenaMarkerColor, s_squareSprite, StageOrder);
        }

        /// <summary>動かない地形のブロックを1つ作る。</summary>
        private static void CreateBlock(string name, Transform parent, Vector3 position, Vector2 size)
        {
            GameObject block = CreateSpriteObject(name, parent, position, size, StageColor, s_squareSprite, StageOrder);
            block.AddComponent<BoxCollider2D>(); // スプライトの大きさに自動で合う
        }

        // =====================================================================
        // プレイヤー・敵・ギミック
        // =====================================================================

        /// <summary>
        /// プレイヤーを1人作る。
        /// 構成：Player（物理・操作）→ VisualRoot（向きと上下で反転する）→ Body / FacingMarker / FirePoint
        /// </summary>
        private static PlayerController BuildPlayer(string name, PlayerId id, Vector3 position, Color color,
            PlayerConfig config, PlayerBullet bulletPrefab)
        {
            GameObject root = new GameObject(name);
            root.transform.position = position;

            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f; // 重力は GravityBody2D がかける
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            rb.interpolation = RigidbodyInterpolation2D.Interpolate;

            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(0.9f, 1.3f);
            box.sharedMaterial = s_noFrictionMaterial;

            root.AddComponent<GravityBody2D>();
            LocalCoopInputHandler input = root.AddComponent<LocalCoopInputHandler>();
            PlayerController player = root.AddComponent<PlayerController>();

            // 見た目（PlayerController がこの Scale をひっくり返して、向きと上下を表す）
            Transform visualRoot = new GameObject("VisualRoot").transform;
            visualRoot.SetParent(root.transform, false);

            CreateSpriteObject("Body", visualRoot, Vector3.zero, new Vector2(0.9f, 1.3f), color, s_squareSprite,
                PlayerOrder);
            // 顔の向きが分かる白い目印（右上に付ける。左を向くと左上、天井に立つと下側に来る）
            CreateSpriteObject("FacingMarker", visualRoot, new Vector3(0.35f, 0.25f, 0f), new Vector2(0.3f, 0.22f),
                Color.white, s_squareSprite, PlayerOrder + 1);

            Transform firePoint = new GameObject("FirePoint").transform;
            firePoint.SetParent(visualRoot, false);
            firePoint.localPosition = new Vector3(0.7f, 0f, 0f);

            // private な [SerializeField] は SerializedObject を通して設定する
            SerializedObject inputSo = new SerializedObject(input);
            SetEnum(inputSo, "_playerId", (int)id);
            SetObject(inputSo, "_inputActions", s_inputActions);
            inputSo.ApplyModifiedPropertiesWithoutUndo();

            SerializedObject playerSo = new SerializedObject(player);
            SetEnum(playerSo, "_playerId", (int)id);
            SetObject(playerSo, "_config", config);
            SetObject(playerSo, "_visualRoot", visualRoot);
            SetObject(playerSo, "_firePoint", firePoint);
            SetObject(playerSo, "_bulletPrefab", bulletPrefab);
            SetLayerMask(playerSo, "_groundLayers", DefaultLayerMask);
            playerSo.ApplyModifiedPropertiesWithoutUndo();

            // プレイヤーは子どもも含めて Ignore Raycast レイヤーにする（理由は PlayerLayer のコメント参照）
            SetLayerRecursively(root, PlayerLayer);

            return player;
        }

        /// <summary>
        /// 2人のプレイヤーをつなぐ紐（PlayerTether）を作る。
        /// 距離や見た目は PlayerTether の初期値をそのまま使い、2人の参照だけを入れる。
        /// </summary>
        private static PlayerTether BuildPlayerTether(PlayerController player1, PlayerController player2)
        {
            GameObject tetherGo = new GameObject("PlayerTether");
            tetherGo.AddComponent<LineRenderer>();
            PlayerTether tether = tetherGo.AddComponent<PlayerTether>();

            SerializedObject so = new SerializedObject(tether);
            SetObject(so, "_player1", player1);
            SetObject(so, "_player2", player2);
            so.ApplyModifiedPropertiesWithoutUndo();

            return tether;
        }

        /// <summary>敵のプレハブをシーンに1体置く（プレハブとのつながりを残す）。</summary>
        private static EnemyController PlaceEnemy(EnemyController enemyPrefab, string name, Transform parent,
            Vector3 position)
        {
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(enemyPrefab.gameObject);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = position;
            return go.GetComponent<EnemyController>();
        }

        /// <summary>エリア3の奥で、敵を定期的に生み出すスポナーを作る。</summary>
        private static EnemySpawner BuildEnemySpawner(EnemyController enemyPrefab)
        {
            GameObject go = new GameObject("EnemySpawner_A3");
            go.transform.position = new Vector3(34f, -4.5f, 0f);

            // 出てくる場所：床の上と、ボス部屋手前の足場の上
            Transform spawnPoint1 = new GameObject("SpawnPoint_1").transform;
            spawnPoint1.SetParent(go.transform, false);
            spawnPoint1.position = new Vector3(34f, -4.5f, 0f);

            Transform spawnPoint2 = new GameObject("SpawnPoint_2").transform;
            spawnPoint2.SetParent(go.transform, false);
            spawnPoint2.position = new Vector3(37f, -1.5f, 0f);

            EnemySpawner spawner = go.AddComponent<EnemySpawner>();
            SerializedObject so = new SerializedObject(spawner);
            SetObject(so, "_enemyPrefab", enemyPrefab);
            SetObjectArray(so, "_spawnPoints", new Object[] { spawnPoint1, spawnPoint2 });
            SetFloat(so, "_spawnInterval", 6.0f);
            SetInt(so, "_maxAliveCount", 2);
            SetBool(so, "_shouldAutoSpawnOnPlay", true);
            SetBool(so, "_shouldSpawnOnStart", false);
            so.ApplyModifiedPropertiesWithoutUndo();

            return spawner;
        }

        /// <summary>
        /// 重力で動くギミック（箱・瓦礫・崩れる壁）を1つ作る。
        /// T には GravityCrate / GravityDebris / BreakableWall のどれかを指定する。
        /// </summary>
        private static T BuildGimmick<T>(string name, Transform parent, Vector3 position, Vector2 size, Color color,
            float mass) where T : GravityObjectBase
        {
            GameObject go = CreateSpriteObject(name, parent, position, size, color, s_squareSprite, GimmickOrder);

            Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
            rb.gravityScale = 0f;
            rb.mass = mass;
            rb.freezeRotation = true;
            rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

            go.AddComponent<BoxCollider2D>();
            go.AddComponent<GravityBody2D>();
            T gimmick = go.AddComponent<T>();

            ParticleSystem aura = CreateGravityAura(go.transform);

            SerializedObject so = new SerializedObject(gimmick);
            SetObject(so, "_config", s_gimmickConfig);
            SetLayerMask(so, "_crushTargetLayers", DefaultLayerMask);
            SetObject(so, "_gravityAuraParticle", aura);
            so.ApplyModifiedPropertiesWithoutUndo();

            return gimmick;
        }

        /// <summary>
        /// 「重力で動かせる物」だと分かるように、周りにキラキラした粒を出すパーティクルを作る。
        /// </summary>
        private static ParticleSystem CreateGravityAura(Transform parent)
        {
            GameObject go = new GameObject("GravityAura");
            go.transform.SetParent(parent, false);

            ParticleSystem particle = go.AddComponent<ParticleSystem>();

            ParticleSystem.MainModule main = particle.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 0.9f;
            main.startSpeed = 0.5f;
            main.startSize = 0.15f;
            main.startColor = AuraColor;
            main.maxParticles = 60;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            // 親の Scale は「出てくる範囲」だけに使い、粒の大きさは変えない
            main.scalingMode = ParticleSystemScalingMode.Shape;

            ParticleSystem.EmissionModule emission = particle.emission;
            emission.rateOverTime = 15f;

            // 物の形（四角）より少し大きい範囲から、いろいろな向きに出す
            ParticleSystem.ShapeModule shape = particle.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(1.2f, 1.2f, 0f);
            shape.randomDirectionAmount = 1f;

            // だんだん透明にして消す
            ParticleSystem.ColorOverLifetimeModule colorOverLifetime = particle.colorOverLifetime;
            colorOverLifetime.enabled = true;
            Gradient gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            colorOverLifetime.color = new ParticleSystem.MinMaxGradient(gradient);

            ParticleSystemRenderer particleRenderer = go.GetComponent<ParticleSystemRenderer>();
            particleRenderer.sharedMaterial = s_auraMaterial;
            particleRenderer.sortingOrder = AuraOrder; // 物の後ろに出して、ふちが光って見えるようにする

            return particle;
        }

        // =====================================================================
        // ボス
        // =====================================================================

        /// <summary>
        /// ボスを作る。
        /// 構成：Boss（物理・動き）→ VisualRoot（進む向きで左右反転）→ Body / Eye、SpawnPoint、FirePoint
        /// 逃げる道すじ（ChaseWaypoints）とボス戦の巡回地点（BattleWaypoints）も作る。
        /// </summary>
        private static BossController BuildBoss(BossConfig bossConfig, EnemyController enemyPrefab,
            GravityDebris debrisPrefab, BossProjectile projectilePrefab, out SpriteRenderer bodyRenderer)
        {
            GameObject root = new GameObject("Boss");
            root.transform.position = new Vector3(-5.5f, 1.8f, 0f);

            // ボスは自分で決まった道すじを動くので Kinematic（重力や押し合いで動かない）
            Rigidbody2D rb = root.AddComponent<Rigidbody2D>();
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
            rb.freezeRotation = true;

            BoxCollider2D box = root.AddComponent<BoxCollider2D>();
            box.size = new Vector2(2.2f, 2.2f);
            box.isTrigger = false;

            BossController boss = root.AddComponent<BossController>();

            // 見た目
            Transform visualRoot = new GameObject("VisualRoot").transform;
            visualRoot.SetParent(root.transform, false);
            GameObject body = CreateSpriteObject("Body", visualRoot, Vector3.zero, new Vector2(2.2f, 2.2f), BossColor,
                s_squareSprite, BossOrder);
            CreateSpriteObject("Eye", visualRoot, new Vector3(0.55f, 0.35f, 0f), new Vector2(0.5f, 0.4f),
                BossEyeColor, s_squareSprite, BossOrder + 1);
            bodyRenderer = body.GetComponent<SpriteRenderer>();

            // 敵や瓦礫を出す位置（ボスの当たり判定の外にして、出てすぐ重ならないようにする）
            Transform spawnPoint = new GameObject("SpawnPoint").transform;
            spawnPoint.SetParent(root.transform, false);
            spawnPoint.localPosition = new Vector3(-1.8f, -0.8f, 0f);

            // 弾が出る位置
            Transform firePoint = new GameObject("FirePoint").transform;
            firePoint.SetParent(root.transform, false);
            firePoint.localPosition = new Vector3(-1.3f, 0f, 0f);

            // 道すじ（ボスの子どもにすると一緒に動いてしまうので、別のオブジェクトにまとめる）
            Transform waypointRoot = new GameObject("BossWaypoints").transform;
            Transform[] chaseWaypoints = CreateWaypoints("ChaseWaypoints", waypointRoot, new[]
            {
                new Vector2(-5.5f, 1.8f),
                new Vector2(5f, 2.5f),
                new Vector2(16f, 1.0f),
                new Vector2(28f, 2.5f),
                new Vector2(40f, 1.2f),
                new Vector2(63f, 1.8f),
            });
            Transform[] battleWaypoints = CreateWaypoints("BattleWaypoints", waypointRoot, new[]
            {
                new Vector2(66f, 2.8f),
                new Vector2(66f, -1.2f),
                new Vector2(59f, 2.8f),
                new Vector2(59f, -1.2f),
            });

            SerializedObject so = new SerializedObject(boss);
            SetObject(so, "_config", bossConfig);
            SetObject(so, "_visualRoot", visualRoot);
            SetBool(so, "_canTakeDamageInChase", true);
            SetInt(so, "_crushDamage", 6);
            SetObjectArray(so, "_chaseWaypoints", chaseWaypoints);
            // 最後の地点ではボス戦に入らず、プレイヤーがボス部屋に入るのを待つ（BossArenaTrigger で始める）
            SetBool(so, "_shouldAutoEnterBattleAtLastWaypoint", false);
            SetObject(so, "_enemyPrefab", enemyPrefab);
            SetObject(so, "_debrisPrefab", debrisPrefab);
            SetObject(so, "_spawnPoint", spawnPoint);
            SetInt(so, "_maxSpawnedEnemies", 3);
            SetObjectArray(so, "_battleWaypoints", battleWaypoints);
            SetFloat(so, "_battleMoveSpeed", 3.2f);
            SetObject(so, "_projectilePrefab", projectilePrefab);
            SetObject(so, "_firePoint", firePoint);
            SetFloat(so, "_projectileSpeed", 8.5f);
            SetInt(so, "_projectileDamage", 1);
            so.ApplyModifiedPropertiesWithoutUndo();

            return boss;
        }

        /// <summary>地点（空の Transform）を順番に作って、配列で返す。</summary>
        private static Transform[] CreateWaypoints(string groupName, Transform parent, Vector2[] positions)
        {
            Transform group = new GameObject(groupName).transform;
            group.SetParent(parent, false);

            Transform[] waypoints = new Transform[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                Transform point = new GameObject($"{groupName}_{i}").transform;
                point.SetParent(group, false);
                point.position = new Vector3(positions[i].x, positions[i].y, 0f);
                waypoints[i] = point;
            }
            return waypoints;
        }

        /// <summary>
        /// ボス部屋の入口のトリガーを作る。プレイヤーが入るとボス戦が始まり、カメラがボス部屋に固定される。
        /// </summary>
        private static void BuildBossArenaTrigger(BossController boss, CoopCameraController coopCamera,
            SpriteRenderer bossBodyRenderer)
        {
            GameObject go = new GameObject("BossArenaTrigger");
            go.transform.position = new Vector3(58f, 0f, 0f);

            // トリガーはプレイヤーと同じ Ignore Raycast レイヤーにする。
            // Default のままだと、弾（_groundLayers = Default）がボス部屋に入った瞬間に「地形」とみなして消えてしまうため。
            go.layer = PlayerLayer;

            // X = +44 〜 +72 のボス部屋全体をおおう
            BoxCollider2D area = go.AddComponent<BoxCollider2D>();
            area.size = new Vector2(28f, 11f);
            area.isTrigger = true;

            BossArenaTrigger trigger = go.AddComponent<BossArenaTrigger>();
            SerializedObject triggerSo = new SerializedObject(trigger);
            SetObject(triggerSo, "_bossController", boss);
            SetBool(triggerSo, "_shouldRequireBothPlayers", false);
            triggerSo.ApplyModifiedPropertiesWithoutUndo();

            MockBossArenaBridge bridge = go.AddComponent<MockBossArenaBridge>();
            SerializedObject bridgeSo = new SerializedObject(bridge);
            SetObject(bridgeSo, "_bossArenaTrigger", trigger);
            SetObject(bridgeSo, "_bossController", boss);
            SetObject(bridgeSo, "_coopCamera", coopCamera);
            SetVector2(bridgeSo, "_arenaCenter", new Vector2(58f, 0f));
            SetFloat(bridgeSo, "_arenaOrthoSize", 7.8f);
            SetObject(bridgeSo, "_bossSpriteRenderer", bossBodyRenderer);
            bridgeSo.ApplyModifiedPropertiesWithoutUndo();
        }

        // =====================================================================
        // カメラ
        // =====================================================================

        /// <summary>
        /// カメラを作る（Cinemachine 3）。
        /// Main Camera（Brain）← CoopCinemachineCamera（TargetGroup を追いかける）← CoopTargetGroup（2人）
        /// ズームとボス部屋での固定は CoopCameraController が行う。
        /// </summary>
        private static CoopCameraController BuildCamera(PlayerController player1, PlayerController player2)
        {
            const float startOrthoSize = 7.2f;

            // ---- Main Camera ----
            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            cameraObject.transform.position = new Vector3(-10f, 0f, -10f);

            Camera mainCamera = cameraObject.AddComponent<Camera>();
            mainCamera.orthographic = true;
            mainCamera.orthographicSize = startOrthoSize;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = BackgroundColor;

            cameraObject.AddComponent<AudioListener>();
            cameraObject.AddComponent<CinemachineBrain>();

            // ---- 2人をまとめるターゲットグループ（中身は CoopCameraController が入れる） ----
            GameObject groupObject = new GameObject("CoopTargetGroup");
            CinemachineTargetGroup targetGroup = groupObject.AddComponent<CinemachineTargetGroup>();

            // ---- Cinemachine カメラ ----
            GameObject vcamObject = new GameObject("CoopCinemachineCamera");
            vcamObject.transform.position = new Vector3(-10f, 0f, -10f);

            CinemachineCamera cinemachineCamera = vcamObject.AddComponent<CinemachineCamera>();
            cinemachineCamera.Follow = targetGroup.transform;
            LensSettings lens = cinemachineCamera.Lens;
            lens.ModeOverride = LensSettings.OverrideModes.Orthographic;
            lens.OrthographicSize = startOrthoSize;
            cinemachineCamera.Lens = lens;

            CinemachinePositionComposer composer = vcamObject.AddComponent<CinemachinePositionComposer>();
            composer.CameraDistance = 10f;
            composer.Damping = new Vector3(0.25f, 0.25f, 0f);

            // 画面揺れ（Impulse）を受け取る。AddComponent では Reset の初期値が入らないことがあるので、明示的に設定する
            CinemachineImpulseListener listener = vcamObject.AddComponent<CinemachineImpulseListener>();
            listener.ApplyAfter = CinemachineCore.Stage.Noise;
            listener.ChannelMask = 1;
            listener.Gain = 1f;
            listener.Use2DDistance = true;
            listener.UseCameraSpace = true;
            listener.ReactionSettings = new CinemachineImpulseListener.ImpulseReaction
            {
                AmplitudeGain = 1f,
                FrequencyGain = 1f,
                Duration = 1f,
            };

            // ---- カメラが動ける範囲（床の下の何もない所や、天井の外を映さないようにする） ----
            GameObject boundsObject = new GameObject("CameraBounds");
            // 弾が「地形」とみなして消えないように、プレイヤーと同じ Ignore Raycast レイヤーにする
            boundsObject.layer = PlayerLayer;

            // ステージ全体（X = -21 〜 +73、Y = -7.8 〜 +7.8）をおおう四角形
            PolygonCollider2D boundsCollider = boundsObject.AddComponent<PolygonCollider2D>();
            boundsCollider.isTrigger = true;
            boundsCollider.points = new Vector2[]
            {
                new Vector2(-21f, -7.8f),
                new Vector2(73f, -7.8f),
                new Vector2(73f, 7.8f),
                new Vector2(-21f, 7.8f),
            };

            // Cinemachine カメラを、上の四角形の中に閉じこめる
            CinemachineConfiner2D confiner = vcamObject.AddComponent<CinemachineConfiner2D>();
            confiner.BoundingShape2D = boundsCollider;
            confiner.Damping = 0.2f;
            // 形を変えたので、次のフレームで範囲を計算し直させる
            confiner.InvalidateBoundingShapeCache();

            // ---- 2人用カメラの制御 ----
            CoopCameraController coopCamera = cameraObject.AddComponent<CoopCameraController>();
            SerializedObject so = new SerializedObject(coopCamera);
            SetObject(so, "_targetGroup", targetGroup);
            SetObject(so, "_cinemachineCamera", cinemachineCamera);
            SetObject(so, "_fallbackCamera", mainCamera);
            SetObjectArray(so, "_players", new Object[] { player1, player2 });
            SetFloat(so, "_paddingX", 4.5f);
            SetFloat(so, "_paddingY", 2.5f);
            SetFloat(so, "_minOrthoSize", 7.2f);
            SetFloat(so, "_maxOrthoSize", 9.5f);
            SetFloat(so, "_zoomSmoothTime", 0.35f);
            so.ApplyModifiedPropertiesWithoutUndo();

            return coopCamera;
        }

        // =====================================================================
        // マネージャーと UI
        // =====================================================================

        /// <summary>
        /// ゲーム進行・重力・演出・HUD をまとめたオブジェクトを作る。
        /// </summary>
        private static void BuildManagers(GravityConfig gravityConfig, PlayerController player1,
            PlayerController player2, BossController boss, GravityCrate[] crates)
        {
            GameObject go = new GameObject("Managers");

            // ---- ゲームの進行（タイトルから始める） ----
            InGameManager gameManager = go.AddComponent<InGameManager>();
            SerializedObject managerSo = new SerializedObject(gameManager);
            SetEnum(managerSo, "_initialState", (int)GameState.Title);
            SetInt(managerSo, "_teamMaxHp", 6); // 2人で共有する HP（InGameManager の初期値と同じ値を明示する）
            managerSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 重力 ----
            GravityController gravityController = go.AddComponent<GravityController>();
            SerializedObject gravitySo = new SerializedObject(gravityController);
            SetObject(gravitySo, "_config", gravityConfig);
            gravitySo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 演出（ヒットストップ・画面揺れ） ----
            go.AddComponent<HitStopManager>();

            // 画面揺れの発生元。初期値の形（Custom・空のカーブ）では揺れないので、Bump の形にしておく
            CinemachineImpulseSource impulseSource = go.AddComponent<CinemachineImpulseSource>();
            impulseSource.ImpulseDefinition = new CinemachineImpulseDefinition
            {
                ImpulseChannel = 1,
                ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump,
                CustomImpulseShape = new AnimationCurve(),
                ImpulseDuration = 0.2f,
                ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Uniform,
                DissipationDistance = 100f,
                DissipationRate = 0.25f,
                PropagationSpeed = 343f,
            };
            // 2D なので、縦と少し横に揺らす（GenerateImpulseWithForce はこの向き × 強さで揺らす）
            impulseSource.DefaultVelocity = new Vector3(0.4f, -1f, 0f);

            GameFeedbackHub feedbackHub = go.AddComponent<GameFeedbackHub>();
            SerializedObject feedbackSo = new SerializedObject(feedbackHub);
            SetObject(feedbackSo, "_impulseSource", impulseSource);
            feedbackSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 本番の HUD（画面の部品は無いので、データ（Model）だけを使う） ----
            HudPresenter hudPresenter = go.AddComponent<HudPresenter>();
            SerializedObject presenterSo = new SerializedObject(hudPresenter);
            SetObject(presenterSo, "_bossController", boss);
            presenterSo.ApplyModifiedPropertiesWithoutUndo();

            // ---- 画面の切り替え（TMP を使わず、空のパネルで代わりにする） ----
            GameFlowUI gameFlowUI = BuildGameFlowUI(go.transform);

            // ---- テスト用の HUD（OnGUI） ----
            MockPlayHud hud = go.AddComponent<MockPlayHud>();
            SerializedObject hudSo = new SerializedObject(hud);
            SetObject(hudSo, "_player1", player1);
            SetObject(hudSo, "_player2", player2);
            SetObject(hudSo, "_bossController", boss);
            SetObject(hudSo, "_hudPresenter", hudPresenter);
            SetObject(hudSo, "_gameFlowUI", gameFlowUI);
            SetObjectArray(hudSo, "_crates", crates);
            hudSo.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// GameFlowUI と、ステートごとに切り替わる空のパネルを作る。
        /// 見た目は MockPlayHud（OnGUI）が出すので、パネルは中身の無い GameObject でよい。
        /// </summary>
        private static GameFlowUI BuildGameFlowUI(Transform managers)
        {
            Transform panels = new GameObject("GameFlowPanels").transform;
            panels.SetParent(managers, false);

            GameObject titlePanel = CreateEmptyChild("TitlePanel", panels);
            GameObject hudPanel = CreateEmptyChild("HudPanel", panels);
            GameObject clearPanel = CreateEmptyChild("ClearPanel", panels);
            GameObject gameOverPanel = CreateEmptyChild("GameOverPanel", panels);
            GameObject creditsPanel = CreateEmptyChild("CreditsPanel", panels);

            GameFlowUI gameFlowUI = managers.gameObject.AddComponent<GameFlowUI>();
            SerializedObject so = new SerializedObject(gameFlowUI);
            SetObject(so, "_titlePanel", titlePanel);
            SetObject(so, "_hudPanel", hudPanel);
            SetObject(so, "_clearPanel", clearPanel);
            SetObject(so, "_gameOverPanel", gameOverPanel);
            SetObject(so, "_creditsPanel", creditsPanel);
            so.ApplyModifiedPropertiesWithoutUndo();

            return gameFlowUI;
        }

        /// <summary>中身の無い子オブジェクトを作る。</summary>
        private static GameObject CreateEmptyChild(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go;
        }

        // =====================================================================
        // SerializedObject の小さな便利関数
        // =====================================================================

        // 下の Set〇〇 関数は、値を入れるだけで Apply はしない（呼び出し側で ApplyModifiedPropertiesWithoutUndo を呼ぶ）。
        // 項目が見つからない・型が違うときは、黙って無視せずにエラーを出して組み立てを止める。

        /// <summary>
        /// [SerializeField] の項目を名前で探す。
        /// 見つからない、または型が違うときは、エラーを出して例外で止める（名前の変更に気づけるようにする）。
        /// </summary>
        private static SerializedProperty FindPropertyOrThrow(SerializedObject so, string propertyName,
            SerializedPropertyType expectedType)
        {
            string targetName = so.targetObject.GetType().Name;

            SerializedProperty property = so.FindProperty(propertyName);
            if (property == null)
            {
                string message = $"[MockSceneBuilder] {targetName} に [SerializeField] \"{propertyName}\" が見つかりません。" +
                    "本番スクリプトのフィールド名が変わっていないか確認してください。";
                Debug.LogError(message);
                throw new System.InvalidOperationException(message);
            }

            if (property.propertyType != expectedType)
            {
                string message = $"[MockSceneBuilder] {targetName}.{propertyName} の型が {property.propertyType} です" +
                    $"（{expectedType} のつもりで値を入れようとしました）。";
                Debug.LogError(message);
                throw new System.InvalidOperationException(message);
            }

            s_writtenPropertyNames.Add(propertyName);
            return property;
        }

        /// <summary>int の [SerializeField] に値を入れる。</summary>
        private static void SetInt(SerializedObject so, string propertyName, int value)
        {
            FindPropertyOrThrow(so, propertyName, SerializedPropertyType.Integer).intValue = value;
        }

        /// <summary>float の [SerializeField] に値を入れる。</summary>
        private static void SetFloat(SerializedObject so, string propertyName, float value)
        {
            FindPropertyOrThrow(so, propertyName, SerializedPropertyType.Float).floatValue = value;
        }

        /// <summary>bool の [SerializeField] に値を入れる。</summary>
        private static void SetBool(SerializedObject so, string propertyName, bool value)
        {
            FindPropertyOrThrow(so, propertyName, SerializedPropertyType.Boolean).boolValue = value;
        }

        /// <summary>enum の [SerializeField] に値を入れる（enum の数値をそのまま入れる）。</summary>
        private static void SetEnum(SerializedObject so, string propertyName, int value)
        {
            FindPropertyOrThrow(so, propertyName, SerializedPropertyType.Enum).intValue = value;
        }

        /// <summary>LayerMask の [SerializeField] に値を入れる。</summary>
        private static void SetLayerMask(SerializedObject so, string propertyName, int mask)
        {
            FindPropertyOrThrow(so, propertyName, SerializedPropertyType.LayerMask).intValue = mask;
        }

        /// <summary>Vector2 の [SerializeField] に値を入れる。</summary>
        private static void SetVector2(SerializedObject so, string propertyName, Vector2 value)
        {
            FindPropertyOrThrow(so, propertyName, SerializedPropertyType.Vector2).vector2Value = value;
        }

        /// <summary>参照（GameObject・コンポーネント・アセット）の [SerializeField] に値を入れる。</summary>
        private static void SetObject(SerializedObject so, string propertyName, Object value)
        {
            FindPropertyOrThrow(so, propertyName, SerializedPropertyType.ObjectReference).objectReferenceValue = value;
        }

        /// <summary>配列（List も可）の [SerializeField] に、まとめて参照を入れる。</summary>
        private static void SetObjectArray(SerializedObject so, string propertyName, Object[] values)
        {
            SerializedProperty array = FindPropertyOrThrow(so, propertyName, SerializedPropertyType.Generic);
            if (!array.isArray)
            {
                string message = $"[MockSceneBuilder] {so.targetObject.GetType().Name}.{propertyName} は配列ではありません。";
                Debug.LogError(message);
                throw new System.InvalidOperationException(message);
            }

            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }
        }

        // =====================================================================
        // 設定アセット（ScriptableObject）の書き込みと、入れ忘れのチェック
        // =====================================================================

        /// <summary>設定アセットへの書き込みを始める（どの項目に値を入れたかの記録をリセットする）。</summary>
        private static SerializedObject BeginConfig(ScriptableObject config)
        {
            s_writtenPropertyNames.Clear();
            return new SerializedObject(config);
        }

        /// <summary>
        /// 設定アセットへの書き込みを終える。
        /// Inspector に出る項目のうち、1つでも値を入れ忘れていたらエラーを出して止める。
        /// </summary>
        private static void EndConfig(SerializedObject so)
        {
            SerializedProperty property = so.GetIterator();
            bool hasNext = property.NextVisible(true); // 最初の1つ目（m_Script）に進む
            while (hasNext)
            {
                bool isScriptField = property.name == "m_Script";
                if (!isScriptField && !s_writtenPropertyNames.Contains(property.name))
                {
                    string message = $"[MockSceneBuilder] {so.targetObject.name} の \"{property.name}\" に値を入れ忘れています。" +
                        "MockSceneBuilder の Build〇〇Config に追加してください。";
                    Debug.LogError(message);
                    throw new System.InvalidOperationException(message);
                }
                hasNext = property.NextVisible(false); // 子の項目には入らず、次の項目へ進む
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(so.targetObject);
        }
    }
}
