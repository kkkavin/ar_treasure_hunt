using ARTreasureHunt.Core;
using ARTreasureHunt.MiniGames.Basketball;
using ARTreasureHunt.MiniGames.Maze;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.InputSystem.OnScreen;
using UnityEngine.UI;

namespace ARTreasureHunt.Editor
{
    /// <summary>
    /// Editor utility to assemble clean, self-contained AR mini-game prefabs and MiniGameData assets.
    /// </summary>
    public static class MiniGamePrefabBuilders
    {
        private const string MazeRootPath = "Assets/_Project/MiniGames/Maze";
        private const string BasketballRootPath = "Assets/_Project/MiniGames/Basketball";
        private const string ScriptableObjectsPath = "Assets/_Project/ScriptableObjects";

        [MenuItem("AR Treasure Hunt/Step 3a - Build Maze Prefab & Data")]
        public static void BuildMazePrefabAndData()
        {
            EnsureFolder("Assets/_Project", "ScriptableObjects");
            EnsureFolder(MazeRootPath, "Prefabs");

            GameObject level1 = AssetDatabase.LoadAssetAtPath<GameObject>($"{MazeRootPath}/Prefabs/Level 1.prefab");
            GameObject level2 = AssetDatabase.LoadAssetAtPath<GameObject>($"{MazeRootPath}/Prefabs/Level 2.prefab");
            Sprite joystickSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Game1/Maze/mSprites/joystick.png");

            if (level1 == null || level2 == null)
            {
                Debug.LogError("[MiniGamePrefabBuilders] Could not find Level 1.prefab or Level 2.prefab under Assets/_Project/MiniGames/Maze/Prefabs/.");
                return;
            }

            GameObject root = new GameObject("MazeMiniGame");
            try
            {
                MazeMiniGame miniGame = root.AddComponent<MazeMiniGame>();

                GameObject boardRoot = new GameObject("BoardRoot");
                boardRoot.transform.SetParent(root.transform, false);

                // Self-contained UI Canvas (no EventSystem or ARCamera inside mini-game prefab)
                GameObject canvasGo = new GameObject("MazeCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(root.transform, false);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 20;

                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080f, 1920f);
                scaler.matchWidthOrHeight = 0.5f;

                // Controls overlay + virtual joystick
                GameObject controlsOverlay = CreateStretchPanel("ControlsOverlay", canvasGo.transform, Color.clear, false);
                TMP_Text progressText = CreateLabel("ProgressText", controlsOverlay.transform, "Level 1  •  Pellets: 0/4", 36,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(700f, 80f));

                GameObject joystickPad = new GameObject("JoystickPad", typeof(RectTransform), typeof(Image));
                joystickPad.transform.SetParent(controlsOverlay.transform, false);
                RectTransform padRect = joystickPad.GetComponent<RectTransform>();
                padRect.anchorMin = new Vector2(0f, 0f);
                padRect.anchorMax = new Vector2(0f, 0f);
                padRect.pivot = new Vector2(0.5f, 0.5f);
                padRect.anchoredPosition = new Vector2(210f, 220f);
                padRect.sizeDelta = new Vector2(260f, 260f);
                Image padImg = joystickPad.GetComponent<Image>();
                padImg.color = new Color(1f, 1f, 1f, 0.16f);
                if (joystickSprite != null) padImg.sprite = joystickSprite;

                GameObject handle = new GameObject("JoystickHandle", typeof(RectTransform), typeof(Image), typeof(OnScreenStick));
                handle.transform.SetParent(joystickPad.transform, false);
                RectTransform handleRect = handle.GetComponent<RectTransform>();
                handleRect.sizeDelta = new Vector2(120f, 120f);
                Image handleImg = handle.GetComponent<Image>();
                handleImg.color = new Color(1f, 0.85f, 0.2f, 0.8f);
                if (joystickSprite != null) handleImg.sprite = joystickSprite;

                OnScreenStick stick = handle.GetComponent<OnScreenStick>();
                stick.movementRange = 95f;
                SerializedObject stickSo = new SerializedObject(stick);
                stickSo.FindProperty("m_ControlPath").stringValue = "<Gamepad>/leftStick";
                stickSo.ApplyModifiedPropertiesWithoutUndo();

                // Game Over Panel
                GameObject gameOverPanel = CreateStretchPanel("GameOverPanel", canvasGo.transform, new Color(0f, 0f, 0f, 0.72f), true);
                CreateLabel("GameOverLabel", gameOverPanel.transform, "Caught by a Ghost!", 52,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(780f, 120f));
                Button retryBtn = CreateButton("RetryButton", gameOverPanel.transform, "Retry Level", new Vector2(0f, -40f));
                UnityEventTools.AddPersistentListener(retryBtn.onClick, miniGame.RestartCurrentLevel);
                gameOverPanel.SetActive(false);

                // Boss / Level 2 Transition Panel
                GameObject bossPanel = CreateStretchPanel("BossPanel", canvasGo.transform, new Color(0f, 0f, 0f, 0.72f), true);
                CreateLabel("BossLabel", bossPanel.transform, "Level 1 Cleared!\nReady for Boss Level?", 48,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 100f), new Vector2(820f, 160f));
                Button nextLevelBtn = CreateButton("NextLevelButton", bossPanel.transform, "Start Level 2", new Vector2(0f, -50f));
                UnityEventTools.AddPersistentListener(nextLevelBtn.onClick, miniGame.LoadLevel2);
                bossPanel.SetActive(false);

                // Win Panel
                GameObject winPanel = CreateStretchPanel("WinPanel", canvasGo.transform, new Color(0.05f, 0.16f, 0.08f, 0.78f), true);
                CreateLabel("WinLabel", winPanel.transform, "Maze Cleared!", 56,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(780f, 120f));
                Button claimBtn = CreateButton("ClaimButton", winPanel.transform, "Claim Treasure", new Vector2(0f, -60f));
                UnityEventTools.AddPersistentListener(claimBtn.onClick, miniGame.TriggerWinImmediately);
                winPanel.SetActive(false);

                // Wire MazeMiniGame serialized fields
                SerializedObject mgSo = new SerializedObject(miniGame);
                mgSo.FindProperty("level1Prefab").objectReferenceValue = level1;
                mgSo.FindProperty("level2Prefab").objectReferenceValue = level2;
                mgSo.FindProperty("mazeBoardParent").objectReferenceValue = boardRoot.transform;
                mgSo.FindProperty("controlsOverlay").objectReferenceValue = controlsOverlay;
                mgSo.FindProperty("gameOverPanel").objectReferenceValue = gameOverPanel;
                mgSo.FindProperty("bossPanel").objectReferenceValue = bossPanel;
                mgSo.FindProperty("winPanel").objectReferenceValue = winPanel;
                mgSo.FindProperty("progressText").objectReferenceValue = progressText;
                mgSo.ApplyModifiedPropertiesWithoutUndo();

                string prefabPath = $"{MazeRootPath}/Prefabs/MazeMiniGame.prefab";
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);

                CreateOrUpdateMiniGameData(
                    $"{ScriptableObjectsPath}/MazeData.asset",
                    "AR Maze",
                    "Guide Chomp through both levels and collect all 4 power pellets while avoiding ghosts.",
                    PlaneAlignmentRequirement.Horizontal,
                    savedPrefab,
                    1f,
                    300);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[MiniGamePrefabBuilders] Built {prefabPath} and {ScriptableObjectsPath}/MazeData.asset.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [MenuItem("AR Treasure Hunt/Step 3b - Build Basketball Prefab & Data")]
        public static void BuildBasketballPrefabAndData()
        {
            EnsureFolder("Assets/_Project", "ScriptableObjects");
            EnsureFolder(BasketballRootPath, "Prefabs");

            const string storeBase = "Assets/Game2/Basketball/Store/MarioParadiso/BasketballRing";
            GameObject ringModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{storeBase}/Meshes/Ring.fbx");
            GameObject netModel = AssetDatabase.LoadAssetAtPath<GameObject>($"{storeBase}/Meshes/Net.fbx");
            Material ringMat = AssetDatabase.LoadAssetAtPath<Material>($"{storeBase}/Meshes/Materials/ring 1.mat");
            Material ballMat = AssetDatabase.LoadAssetAtPath<Material>($"{storeBase}/Materials/basketball.mat");

            if (ringModel == null || netModel == null)
            {
                Debug.LogError("[MiniGamePrefabBuilders] Could not load Ring.fbx or Net.fbx from BasketballRing Store folder.");
                return;
            }

            GameObject root = new GameObject("BasketballMiniGame");
            try
            {
                BasketballMiniGame miniGame = root.AddComponent<BasketballMiniGame>();

                // Vertical wall anchor has +Z pointing out into the room; rotate HoopRoot 180 deg Y so backboard sits on wall & rim faces player.
                GameObject hoopRoot = new GameObject("HoopRoot");
                hoopRoot.transform.SetParent(root.transform, false);
                hoopRoot.transform.localPosition = new Vector3(0f, 0.04f, 0f);
                hoopRoot.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                hoopRoot.transform.localScale = Vector3.one * 0.05f;

                GameObject ringGo = (GameObject)PrefabUtility.InstantiatePrefab(ringModel, hoopRoot.transform);
                ringGo.name = "Ring";
                ringGo.transform.localPosition = new Vector3(-0.019505f, -0.96f, 3.2668f);
                ringGo.transform.localRotation = Quaternion.Euler(0f, -90.38f, 0f);
                ringGo.transform.localScale = new Vector3(3.6746435f, 3.7665098f, 3.6746435f);

                MeshFilter ringMesh = ringGo.GetComponentInChildren<MeshFilter>();
                if (ringMesh != null)
                {
                    MeshCollider ringCol = ringMesh.gameObject.AddComponent<MeshCollider>();
                    ringCol.sharedMesh = ringMesh.sharedMesh;
                }

                if (ringMat != null)
                {
                    MeshRenderer ringRenderer = ringGo.GetComponentInChildren<MeshRenderer>();
                    if (ringRenderer != null)
                    {
                        ringRenderer.sharedMaterials = new[] { ringMat, ringMat };
                    }
                }

                GameObject netGo = (GameObject)PrefabUtility.InstantiatePrefab(netModel, ringGo.transform);
                netGo.name = "Net";
                netGo.transform.localPosition = new Vector3(-1.9468f, 2.4409f, -0.0049472f);
                netGo.transform.localRotation = new Quaternion(0f, -0.37351993f, 0f, -0.9276222f);
                netGo.transform.localScale = new Vector3(1.048427f, 1.1088464f, 1.1365677f);

                MeshFilter netMesh = netGo.GetComponentInChildren<MeshFilter>();
                if (netMesh != null)
                {
                    MeshCollider netCol = netMesh.gameObject.AddComponent<MeshCollider>();
                    netCol.sharedMesh = netMesh.sharedMesh;
                }

                GameObject triggerGo = new GameObject("ScoreTrigger", typeof(SphereCollider), typeof(HoopScore));
                triggerGo.transform.SetParent(hoopRoot.transform, false);
                triggerGo.transform.localPosition = new Vector3(0.052f, 8.070009f, -3.949f);
                triggerGo.transform.localScale = new Vector3(0.65f, 0.9f, 0.65f);
                SphereCollider triggerCol = triggerGo.GetComponent<SphereCollider>();
                triggerCol.isTrigger = true;
                triggerCol.radius = 0.5f;
                HoopScore hoopScore = triggerGo.GetComponent<HoopScore>();

                // Ball rig (attached to Camera.main at runtime by BasketballMiniGame)
                GameObject ballGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ballGo.name = "BasketballBall";
                ballGo.transform.SetParent(root.transform, false);
                ballGo.transform.localScale = Vector3.one * 0.1f;
                if (ballMat != null)
                {
                    ballGo.GetComponent<MeshRenderer>().sharedMaterial = ballMat;
                }

                Rigidbody ballRb = ballGo.AddComponent<Rigidbody>();
                ballRb.mass = 12f;
                ballRb.interpolation = RigidbodyInterpolation.Interpolate;
                ballRb.isKinematic = true;
                ballRb.useGravity = false;

                ball ballScript = ballGo.AddComponent<ball>();
                ballScript.throwForce = 8f;
                ballScript.upwardForce = 20f;
                ballScript.maxSwipeTime = 0.5f;
                ballScript.resetYThreshold = -1f;

                // Self-contained Basketball HUD Canvas
                GameObject canvasGo = new GameObject("BasketballCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
                canvasGo.transform.SetParent(root.transform, false);
                Canvas canvas = canvasGo.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 20;
                CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080f, 1920f);
                scaler.matchWidthOrHeight = 0.5f;

                GameObject hudOverlay = CreateStretchPanel("HudOverlay", canvasGo.transform, Color.clear, false);
                TMP_Text scoreText = CreateLabel("ScoreText", hudOverlay.transform, "Baskets: 0/3", 44,
                    new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(650f, 80f));
                TMP_Text instructionText = CreateLabel("InstructionText", hudOverlay.transform, "Swipe up toward the hoop to shoot!", 30,
                    new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 160f), new Vector2(820f, 70f));

                GameObject winPanel = CreateStretchPanel("WinPanel", canvasGo.transform, new Color(0.05f, 0.16f, 0.08f, 0.78f), true);
                CreateLabel("WinLabel", winPanel.transform, "Swish! 3 Baskets!", 56,
                    new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 70f), new Vector2(780f, 120f));
                Button claimBtn = CreateButton("ClaimButton", winPanel.transform, "Claim Treasure", new Vector2(0f, -60f));
                UnityEventTools.AddPersistentListener(claimBtn.onClick, miniGame.TriggerWinImmediately);
                winPanel.SetActive(false);

                SerializedObject hsSo = new SerializedObject(hoopScore);
                hsSo.FindProperty("winCondition").intValue = 3;
                hsSo.FindProperty("tmpScoreText").objectReferenceValue = scoreText;
                hsSo.FindProperty("victoryUI").objectReferenceValue = winPanel;
                hsSo.ApplyModifiedPropertiesWithoutUndo();

                SerializedObject mgSo = new SerializedObject(miniGame);
                mgSo.FindProperty("ballController").objectReferenceValue = ballScript;
                mgSo.FindProperty("hoopScore").objectReferenceValue = hoopScore;
                mgSo.FindProperty("hoopRoot").objectReferenceValue = hoopRoot.transform;
                mgSo.FindProperty("hudOverlay").objectReferenceValue = hudOverlay;
                mgSo.FindProperty("scoreText").objectReferenceValue = scoreText;
                mgSo.FindProperty("instructionText").objectReferenceValue = instructionText;
                mgSo.FindProperty("winPanel").objectReferenceValue = winPanel;
                mgSo.ApplyModifiedPropertiesWithoutUndo();

                string prefabPath = $"{BasketballRootPath}/Prefabs/BasketballMiniGame.prefab";
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);

                CreateOrUpdateMiniGameData(
                    $"{ScriptableObjectsPath}/BasketballData.asset",
                    "AR Basketball",
                    "Swipe upward from your camera to sink 3 baskets into the wall-mounted hoop.",
                    PlaneAlignmentRequirement.Vertical,
                    savedPrefab,
                    1f,
                    350);

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log($"[MiniGamePrefabBuilders] Built {prefabPath} and {ScriptableObjectsPath}/BasketballData.asset.");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void CreateOrUpdateMiniGameData(
            string assetPath,
            string gameName,
            string description,
            PlaneAlignmentRequirement alignment,
            GameObject prefab,
            float spawnScale,
            int baseScore)
        {
            MiniGameData data = AssetDatabase.LoadAssetAtPath<MiniGameData>(assetPath);
            if (data == null)
            {
                data = ScriptableObject.CreateInstance<MiniGameData>();
                AssetDatabase.CreateAsset(data, assetPath);
            }

            SerializedObject so = new SerializedObject(data);
            so.FindProperty("gameName").stringValue = gameName;
            so.FindProperty("description").stringValue = description;
            so.FindProperty("requiredPlaneAlignment").enumValueIndex = (int)alignment;
            so.FindProperty("gamePrefab").objectReferenceValue = prefab;
            so.FindProperty("spawnScale").floatValue = spawnScale;
            so.FindProperty("baseScoreReward").intValue = baseScore;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);
        }

        private static GameObject CreateStretchPanel(string name, Transform parent, Color bgColor, bool raycastTarget)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            Image img = go.GetComponent<Image>();
            img.color = bgColor;
            img.raycastTarget = raycastTarget;
            return go;
        }

        private static TMP_Text CreateLabel(
            string name,
            Transform parent,
            string text,
            float fontSize,
            Vector2 anchorMin,
            Vector2 anchorMax,
            Vector2 anchoredPos,
            Vector2 size)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = Color.white;
            return tmp;
        }

        private static Button CreateButton(string name, Transform parent, string labelText, Vector2 anchoredPos)
        {
            GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = new Vector2(360f, 96f);

            Image img = go.GetComponent<Image>();
            img.color = new Color(0.16f, 0.62f, 0.36f, 1f);

            CreateLabel("Label", go.transform, labelText, 34,
                Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            return go.GetComponent<Button>();
        }

        private static void EnsureFolder(string parent, string folderName)
        {
            string full = $"{parent}/{folderName}";
            if (!AssetDatabase.IsValidFolder(full))
            {
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }
    }
}
