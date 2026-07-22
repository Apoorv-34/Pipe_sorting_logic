// ============================================================
// PipeSortingSetup.cs
// Editor Wizard — one-click scene setup:
//   1. Creates Art folders
//   2. Creates ball + tube + holder materials
//   3. Creates Ball, Tube, Holder prefabs
//   4. Creates a sample LevelData asset
//   5. Wires LevelBuilder + GameController in the active scene
// ============================================================

using UnityEditor;
using UnityEngine;
using PipeSorting.Data;

namespace PipeSorting.EditorTools
{
    public class PipeSortingSetup : EditorWindow
    {
        private const string PATH_ART       = "Assets/Art";
        private const string PATH_MATERIALS = "Assets/Art/Materials";
        private const string PATH_PREFABS   = "Assets/Art/Prefabs";
        private const string PATH_LEVELS    = "Assets/Levels";

        [MenuItem("PipeSorting/Setup Wizard")]
        public static void ShowWindow()
        {
            var window = GetWindow<PipeSortingSetup>("PipeSorting Setup");
            window.minSize = new Vector2(380, 200);
        }

        private void OnGUI()
        {
            EditorGUILayout.Space(10);
            EditorGUILayout.LabelField("Pipe Sorting — Setup Wizard", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Click 'Run All Steps' to create materials, prefabs, level data, and wire the scene.",
                MessageType.Info);

            EditorGUILayout.Space(15);

            if (GUILayout.Button("⚡ Run All Steps", GUILayout.Height(42)))
                RunAllSteps();
        }

        // --------------------------------------------------------
        // Master
        // --------------------------------------------------------

        public static void RunAllSteps()
        {
            CreateFolders();
            CreateBallMaterials();
            CreateAllPrefabs();
            CreateSampleLevel();
            SetupScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[PipeSortingSetup] ✅ Setup complete!");
        }

        // --------------------------------------------------------
        // Folders
        // --------------------------------------------------------

        private static void CreateFolders()
        {
            EnsureFolder("Assets", "Art");
            EnsureFolder("Assets/Art", "Materials");
            EnsureFolder("Assets/Art", "Prefabs");
            EnsureFolder("Assets", "Levels");
            AssetDatabase.Refresh();
        }

        private static void EnsureFolder(string parent, string child)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + child))
                AssetDatabase.CreateFolder(parent, child);
        }

        // --------------------------------------------------------
        // Materials
        // --------------------------------------------------------

        private static void CreateBallMaterials()
        {
            // Ball colors
            MakeMat("Mat_Red",    new Color(0.95f, 0.22f, 0.22f), smoothness: 0.85f);
            MakeMat("Mat_Green",  new Color(0.15f, 0.82f, 0.45f), smoothness: 0.85f);
            MakeMat("Mat_Orange", new Color(1.00f, 0.60f, 0.05f), smoothness: 0.85f);
            MakeMat("Mat_Blue",   new Color(0.15f, 0.50f, 0.98f), smoothness: 0.85f);
            MakeMat("Mat_Yellow", new Color(1.00f, 0.88f, 0.10f), smoothness: 0.85f);
            MakeMat("Mat_Purple", new Color(0.65f, 0.20f, 0.95f), smoothness: 0.85f);
            MakeMat("Mat_Pink",   new Color(0.98f, 0.42f, 0.75f), smoothness: 0.85f);
            MakeMat("Mat_Cyan",   new Color(0.10f, 0.88f, 0.95f), smoothness: 0.85f);
            MakeMat("Mat_White",  new Color(0.95f, 0.95f, 0.98f), smoothness: 0.85f);

            // Structure materials
            MakeMat("Mat_Glass",  new Color(0.90f, 0.93f, 0.98f), alpha: 0.18f, smoothness: 0.95f);
            MakeMat("Mat_Cap",    new Color(0.96f, 0.96f, 0.98f), smoothness: 0.60f);
            MakeMat("Mat_Funnel", new Color(0.68f, 0.70f, 0.75f), smoothness: 0.50f);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static Material MakeMat(string name, Color color, float alpha = 1f, float smoothness = 0.5f)
        {
            string   path = $"{PATH_MATERIALS}/{name}.mat";
            Material mat  = AssetDatabase.LoadAssetAtPath<Material>(path);

            if (mat == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                             ?? Shader.Find("Standard");
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }

            color.a   = alpha;
            mat.color = color;

            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            else if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);

            if (alpha < 1f)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetFloat("_Mode", 3f);
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = 3000;
            }

            EditorUtility.SetDirty(mat);
            return mat;
        }

        // --------------------------------------------------------
        // Prefabs
        // --------------------------------------------------------

        private static void CreateAllPrefabs()
        {
            CreateBallPrefab();
            CreateTubePrefab();
            CreateHolderPrefab();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void CreateBallPrefab()
        {
            string path = $"{PATH_PREFABS}/Ball.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                AssetDatabase.DeleteAsset(path);

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Ball";
            Object.DestroyImmediate(go.GetComponent<SphereCollider>());

            PrefabUtility.SaveAsPrefabAsset(go, path);
            Object.DestroyImmediate(go);
        }

        private static void CreateTubePrefab()
        {
            string path = $"{PATH_PREFABS}/Tube.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                AssetDatabase.DeleteAsset(path);

            Material matGlass  = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Glass.mat");
            Material matCap    = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Cap.mat");
            Material matFunnel = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Funnel.mat");

            GameObject root = new GameObject("Tube");

            // Glass body
            var glassBody = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glassBody.name = "GlassBody";
            glassBody.transform.SetParent(root.transform);
            glassBody.transform.localPosition = Vector3.zero;
            glassBody.transform.localScale    = new Vector3(1.30f, 1.45f, 1.30f);
            if (matGlass) glassBody.GetComponent<Renderer>().sharedMaterial = matGlass;
            Object.DestroyImmediate(glassBody.GetComponent<CapsuleCollider>());

            // Top cap
            var topCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            topCap.name = "TopCap";
            topCap.transform.SetParent(root.transform);
            topCap.transform.localPosition = new Vector3(0f, 1.50f, 0f);
            topCap.transform.localScale    = new Vector3(1.50f, 0.14f, 1.50f);
            if (matCap) topCap.GetComponent<Renderer>().sharedMaterial = matCap;
            Object.DestroyImmediate(topCap.GetComponent<CapsuleCollider>());

            // Bottom cap
            var botCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            botCap.name = "BottomCap";
            botCap.transform.SetParent(root.transform);
            botCap.transform.localPosition = new Vector3(0f, -1.50f, 0f);
            botCap.transform.localScale    = new Vector3(1.50f, 0.14f, 1.50f);
            if (matCap) botCap.GetComponent<Renderer>().sharedMaterial = matCap;
            Object.DestroyImmediate(botCap.GetComponent<CapsuleCollider>());

            // Funnel nozzle
            var funnel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            funnel.name = "FunnelNozzle";
            funnel.transform.SetParent(root.transform);
            funnel.transform.localPosition = new Vector3(0f, -1.82f, 0f);
            funnel.transform.localScale    = new Vector3(0.70f, 0.25f, 0.70f);
            if (matFunnel) funnel.GetComponent<Renderer>().sharedMaterial = matFunnel;
            Object.DestroyImmediate(funnel.GetComponent<CapsuleCollider>());

            // Anchor points — IMPORTANT: must match names in TubeController.Initialize()
            var topPoint = new GameObject("TopTransferPoint");
            topPoint.transform.SetParent(root.transform);
            topPoint.transform.localPosition = new Vector3(0f, 3.10f, 0f);

            var botPoint = new GameObject("BottomDispensePoint");
            botPoint.transform.SetParent(root.transform);
            botPoint.transform.localPosition = new Vector3(0f, -2.80f, 0f);

            // BoxCollider on root for raycast detection
            // Size.x matches the tube visual (GlassBody scale 1.3) + small padding.
            // Kept narrower than tubeSpacing so adjacent colliders don't overlap.
            var col = root.AddComponent<BoxCollider>();
            col.size   = new Vector3(1.5f, 5.5f, 1.5f);
            col.center = new Vector3(0f, 0.2f, 0f);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        private static void CreateHolderPrefab()
        {
            string path = $"{PATH_PREFABS}/Holder.prefab";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
                AssetDatabase.DeleteAsset(path);

            Material matGlass = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Glass.mat");
            Material matCap   = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Cap.mat");

            GameObject root = new GameObject("Holder");

            // Glass body
            var glassBody = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glassBody.name = "GlassBody";
            glassBody.transform.SetParent(root.transform);
            glassBody.transform.localPosition = Vector3.zero;
            glassBody.transform.localScale    = new Vector3(1.30f, 0.72f, 1.30f);
            if (matGlass) glassBody.GetComponent<Renderer>().sharedMaterial = matGlass;
            Object.DestroyImmediate(glassBody.GetComponent<CapsuleCollider>());

            // Top cap
            var topCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            topCap.name = "TopCap";
            topCap.transform.SetParent(root.transform);
            topCap.transform.localPosition = new Vector3(0f, 0.78f, 0f);
            topCap.transform.localScale    = new Vector3(1.50f, 0.14f, 1.50f);
            if (matCap) topCap.GetComponent<Renderer>().sharedMaterial = matCap;
            Object.DestroyImmediate(topCap.GetComponent<CapsuleCollider>());

            // Bottom cap
            var botCap = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            botCap.name = "BottomCap";
            botCap.transform.SetParent(root.transform);
            botCap.transform.localPosition = new Vector3(0f, -0.78f, 0f);
            botCap.transform.localScale    = new Vector3(1.50f, 0.14f, 1.50f);
            if (matCap) botCap.GetComponent<Renderer>().sharedMaterial = matCap;
            Object.DestroyImmediate(botCap.GetComponent<CapsuleCollider>());

            PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
        }

        // --------------------------------------------------------
        // Sample Level
        // --------------------------------------------------------

        private static void CreateSampleLevel()
        {
            string path = $"{PATH_LEVELS}/LevelData_01.asset";
            if (AssetDatabase.LoadAssetAtPath<LevelData>(path) != null) return;

            var level = ScriptableObject.CreateInstance<LevelData>();
            level.levelNumber  = 1;
            level.tubeSpacing  = 2.2f;   // wide enough so colliders never overlap
            level.stagingAreaY = -2.60f;

            level.tubes = new System.Collections.Generic.List<TubeData>
            {
                new TubeData { bottomSlot = BallColor.Orange, topSlot = BallColor.Green  },
                new TubeData { bottomSlot = BallColor.Green,  topSlot = BallColor.Orange },
                new TubeData { bottomSlot = BallColor.Red,    topSlot = BallColor.Blue   }
            };

            level.initialHolder = new HolderData { slotColor = BallColor.Red };

            AssetDatabase.CreateAsset(level, path);
            AssetDatabase.SaveAssets();
        }

        // --------------------------------------------------------
        // Scene Wiring
        // --------------------------------------------------------

        private static void SetupScene()
        {
            // Camera
            Camera cam = Camera.main ?? Object.FindFirstObjectByType<Camera>();
            if (cam != null)
            {
                cam.tag                = "MainCamera";
                cam.orthographic       = true;
                cam.orthographicSize   = 5.2f;
                cam.transform.position = new Vector3(0f, 0.1f, -10f);
                cam.transform.rotation = Quaternion.identity;
                cam.backgroundColor    = new Color(0.14f, 0.15f, 0.28f);
                cam.clearFlags         = CameraClearFlags.SolidColor;
                EditorUtility.SetDirty(cam.gameObject);
            }

            // Directional light
            Light light = Object.FindFirstObjectByType<Light>();
            if (light && light.type == LightType.Directional)
            {
                light.intensity          = 1.35f;
                light.color              = new Color(1f, 0.98f, 0.92f);
                light.transform.rotation = Quaternion.Euler(45f, -25f, 0f);
                EditorUtility.SetDirty(light.gameObject);
            }

            // LevelBuilder
            var lbGO = GameObject.Find("LevelBuilder") ?? new GameObject("LevelBuilder");
            Undo.RegisterCreatedObjectUndo(lbGO, "Setup LevelBuilder");

            var lb = lbGO.GetComponent<Builder.LevelBuilder>()
                  ?? lbGO.AddComponent<Builder.LevelBuilder>();

            lb.levelData    = AssetDatabase.LoadAssetAtPath<LevelData>($"{PATH_LEVELS}/LevelData_01.asset");
            lb.tubePrefab   = AssetDatabase.LoadAssetAtPath<GameObject>($"{PATH_PREFABS}/Tube.prefab");
            lb.ballPrefab   = AssetDatabase.LoadAssetAtPath<GameObject>($"{PATH_PREFABS}/Ball.prefab");
            lb.holderPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{PATH_PREFABS}/Holder.prefab");

            lb.matRed    = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Red.mat");
            lb.matGreen  = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Green.mat");
            lb.matOrange = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Orange.mat");
            lb.matBlue   = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Blue.mat");
            lb.matYellow = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Yellow.mat");
            lb.matPurple = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Purple.mat");
            lb.matPink   = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Pink.mat");
            lb.matCyan   = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_Cyan.mat");
            lb.matWhite  = AssetDatabase.LoadAssetAtPath<Material>($"{PATH_MATERIALS}/Mat_White.mat");

            lb.tubeInnerRadius  = 0.58f;
            lb.ballDiameter     = 0.19f;
            lb.layersPerSlot    = 7;
            lb.bottomSlotStartY = -1.30f;
            lb.slotGap          = 0.05f;

            EditorUtility.SetDirty(lbGO);

            // GameController (PipeGameController)
            var gcGO = GameObject.Find("GameController") ?? new GameObject("GameController");
            Undo.RegisterCreatedObjectUndo(gcGO, "Setup GameController");

            if (gcGO.GetComponent<Core.PipeGameController>() == null)
                gcGO.AddComponent<Core.PipeGameController>();

            EditorUtility.SetDirty(gcGO);

            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(
                UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene());

            Debug.Log("[PipeSortingSetup] ✅ Scene wired — LevelBuilder + GameController ready.");
        }
    }
}
