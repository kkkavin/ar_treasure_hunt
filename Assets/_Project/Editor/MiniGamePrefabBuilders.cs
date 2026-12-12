using ARTreasureHunt.Core;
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
