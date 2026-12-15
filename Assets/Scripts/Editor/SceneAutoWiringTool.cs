#if UNITY_EDITOR
using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HoldemRoguelike.EditorTools
{
    /// <summary>
    /// 一鍵完成三件事（不直接修改 .unity / .prefab YAML，全程支援 Ctrl+Z 復原）：
    /// 1. 在 BattlePanel 下建立「墨的擦身布」調整橫條 InkClothAdjustPanel（預設隱藏，含 4 個子物件）。
    /// 2. 確保 GameManagers 掛齊 UIManager、GameManager、LocationManager、MapGenerator，並修正 GameManager 預設數值（如 Boss Max HP = 2）。
    /// 3. 自動透過 SerializedObject 綁定這 4 支腳本的所有 Inspector 欄位。
    /// 使用方式：上方選單點選 Tools -> Holdem UI -> Auto-Setup InkCloth Panel & Wire All Managers
    /// </summary>
    public static class SceneAutoWiringTool
    {
        private const string FontAssetPath = "Assets/Art/NotoSansTC-Regular SDF.asset";
        private const string MapNodePrefabPath = "Assets/Prefabs/MapNode_Btn.prefab";

        private static readonly Color PanelBgColor = new Color(0.10f, 0.12f, 0.18f, 0.96f);
        private static readonly Color PlusBtnColor = new Color(0.18f, 0.52f, 0.34f, 1.0f);
        private static readonly Color MinusBtnColor = new Color(0.20f, 0.40f, 0.64f, 1.0f);
        private static readonly Color CancelBtnColor = new Color(0.42f, 0.24f, 0.28f, 1.0f);

        [MenuItem("Tools/Holdem UI/Auto-Setup InkCloth Panel & Wire All Managers", priority = 1)]
        public static void AutoSetupAndWireAll()
        {
            GameObject battlePanel = FindSceneObjectByName("BattlePanel");
            GameObject gameManagersObj = FindSceneObjectByName("GameManagers");

            if (battlePanel == null || gameManagersObj == null)
            {
                EditorUtility.DisplayDialog(
                    "找不到必要場景物件",
                    "請確認已開啟 MainGameScene，且場景中存在 BattlePanel 與 GameManagers。",
                    "確定");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Auto-Setup InkCloth Panel & Wire All Managers");
            int undoGroup = Undo.GetCurrentGroup();

            // 1. 建立（或重建）InkClothAdjustPanel（預設隱藏）
            GameObject inkClothPanel = BuildOrRebuildInkClothPanel(battlePanel.transform);

            // 順手隱藏舊版 Swap_Btn（新版已改由「袖中備牌」道具換牌）
            Transform oldSwapBtn = FindChildRecursive(battlePanel.transform, "Swap_Btn");
            if (oldSwapBtn != null && oldSwapBtn.gameObject.activeSelf)
            {
                Undo.RecordObject(oldSwapBtn.gameObject, "Hide Legacy Swap_Btn");
                oldSwapBtn.gameObject.SetActive(false);
            }

            // 2. 確保 GameManagers 掛齊 4 支腳本
            UIManager uiManager = GetOrAddComponent<UIManager>(gameManagersObj);
            GameManager gameManager = GetOrAddComponent<GameManager>(gameManagersObj);
            LocationManager locationManager = GetOrAddComponent<LocationManager>(gameManagersObj);
            MapGenerator mapGenerator = GetOrAddComponent<MapGenerator>(gameManagersObj);

            List<string> missingWarnings = new List<string>();

            // 3. 自動綁定所有 Inspector 欄位
            WireUIManager(uiManager, missingWarnings);
            WireGameManager(gameManager, uiManager, battlePanel.transform, inkClothPanel.transform, missingWarnings);
            WireLocationManager(locationManager, gameManager, uiManager, missingWarnings);
            WireMapGenerator(mapGenerator, gameManager, locationManager, uiManager, missingWarnings);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(gameManagersObj.scene);
            Selection.activeGameObject = gameManagersObj;

            if (missingWarnings.Count > 0)
            {
                Debug.LogWarning("[SceneAutoWiringTool] 已完成綁定，但以下項目未找到（請於 Inspector 檢查）：\n- " +
                    string.Join("\n- ", missingWarnings));
            }
            else
            {
                Debug.Log("[SceneAutoWiringTool] 完成！已建置 InkClothAdjustPanel、修正 GameManager 數值並綁齊 4 支 Manager 的全部欄位！請按 Ctrl+S 儲存場景。");
            }
        }

        [MenuItem("Tools/Holdem UI/Build InkClothAdjustPanel Only", priority = 25)]
        public static void BuildInkClothPanelOnly()
        {
            GameObject battlePanel = FindSceneObjectByName("BattlePanel");
            if (battlePanel == null)
            {
                EditorUtility.DisplayDialog("找不到 BattlePanel", "請確認已開啟 MainGameScene。", "確定");
                return;
            }

            Undo.IncrementCurrentGroup();
            Undo.SetCurrentGroupName("Build InkClothAdjustPanel");
            int undoGroup = Undo.GetCurrentGroup();

            GameObject panel = BuildOrRebuildInkClothPanel(battlePanel.transform);

            Undo.CollapseUndoOperations(undoGroup);
            EditorSceneManager.MarkSceneDirty(battlePanel.scene);
            Selection.activeGameObject = panel;

            Debug.Log("[SceneAutoWiringTool] 已建立 InkClothAdjustPanel（預設取消勾選隱藏），請按 Ctrl+S 儲存場景。");
        }

        private static GameObject BuildOrRebuildInkClothPanel(Transform battlePanelTransform)
        {
            Transform existing = FindChildRecursive(battlePanelTransform, "InkClothAdjustPanel");
            if (existing != null)
            {
                Undo.DestroyObjectImmediate(existing.gameObject);
            }

            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
            if (font == null)
            {
                font = TMP_Settings.defaultFontAsset;
            }

            Sprite uiSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

            GameObject panelObj = CreateUIObject("InkClothAdjustPanel", battlePanelTransform);
            RectTransform panelRect = panelObj.GetComponent<RectTransform>();
            SetCenteredRect(panelRect, new Vector2(0f, -453f), new Vector2(1060f, 88f));

            Image panelBg = panelObj.AddComponent<Image>();
            panelBg.sprite = uiSprite;
            panelBg.type = Image.Type.Sliced;
            panelBg.color = PanelBgColor;

            // 1. InkClothHint_Text（TMP 提示文字）
            CreateTMPText(
                "InkClothHint_Text",
                panelRect,
                text: "請選擇 +1 或 -1 調整點數",
                font: font,
                fontSize: 24f,
                color: new Color(1.0f, 0.86f, 0.48f, 1.0f),
                alignment: TextAlignmentOptions.MidlineLeft,
                anchoredPos: new Vector2(-205f, 0f),
                sizeDelta: new Vector2(600f, 70f));

            // 2. RankPlus_Btn（點數 +1）
            CreateButton(
                "RankPlus_Btn",
                panelRect,
                label: "點數 +1",
                font: font,
                fontSize: 24f,
                bgColor: PlusBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(175f, 0f),
                sizeDelta: new Vector2(130f, 62f));

            // 3. RankMinus_Btn（點數 -1）
            CreateButton(
                "RankMinus_Btn",
                panelRect,
                label: "點數 -1",
                font: font,
                fontSize: 24f,
                bgColor: MinusBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(320f, 0f),
                sizeDelta: new Vector2(130f, 62f));

            // 4. CancelItem_Btn（取消使用道具）
            CreateButton(
                "CancelItem_Btn",
                panelRect,
                label: "取消",
                font: font,
                fontSize: 24f,
                bgColor: CancelBtnColor,
                btnSprite: uiSprite,
                anchoredPos: new Vector2(455f, 0f),
                sizeDelta: new Vector2(110f, 62f));

            // 預設取消勾選隱藏
            panelObj.SetActive(false);
            return panelObj;
        }

        private static void WireUIManager(UIManager uiManager, List<string> warnings)
        {
            SerializedObject so = new SerializedObject(uiManager);

            SetObjRef(so, "startMenuPanel", FindSceneObjectByName("StartMenuPanel"), warnings);
            SetObjRef(so, "mapPanel", FindSceneObjectByName("MapPanel"), warnings);
            SetObjRef(so, "battlePanel", FindSceneObjectByName("BattlePanel"), warnings);
            SetObjRef(so, "shopPanel", FindSceneObjectByName("ShopPanel"), warnings);
            SetObjRef(so, "eventPanel", FindSceneObjectByName("EventPanel"), warnings);
            SetObjRef(so, "resultPanel", FindSceneObjectByName("ResultPanel"), warnings);
            SetObjRef(so, "topBarHUD", FindSceneObjectByName("TopBar_HUD"), warnings);

            SetObjRef(so, "playerHpText", FindComponentByName<TMP_Text>("PlayerHP_Text"), warnings);
            SetObjRef(so, "goldText", FindComponentByName<TMP_Text>("Gold_Text"), warnings);
            SetObjRef(so, "floorText", FindComponentByName<TMP_Text>("Floor_Text"), warnings);

            SetObjRef(so, "bossNameText", FindComponentByName<TMP_Text>("BossName_Text"), warnings);
            SetObjRef(so, "bossHpText", FindComponentByName<TMP_Text>("BossHP_Text"), warnings);
            SetObjRef(so, "intentDescText", FindComponentByName<TMP_Text>("IntentDesc_Text"), warnings);
            SetObjRef(so, "phaseMsgText", FindComponentByName<TMP_Text>("PhaseMsg_Text"), warnings);
            SetObjRef(so, "handRankText", FindComponentByName<TMP_Text>("HandRank_Text"), warnings);

            SetObjRef(so, "resultTitleText", FindComponentByName<TMP_Text>("ResultTitle_Text"), warnings);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(uiManager);
        }

        private static void WireGameManager(
            GameManager gameManager,
            UIManager uiManager,
            Transform battlePanel,
            Transform inkClothPanel,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(gameManager);

            SetObjRef(so, "uiManager", uiManager, warnings);

            // CardUI 陣列：從 BossHand_Row / Community_Row / PlayerHand_Row 抓取
            SetComponentArrayFromParent<CardUI>(so, "bossCardUIs", FindChildRecursive(battlePanel, "BossHand_Row"), 2, warnings);
            SetComponentArrayFromParent<CardUI>(so, "communityCardUIs", FindChildRecursive(battlePanel, "Community_Row"), 5, warnings);
            SetComponentArrayFromParent<CardUI>(so, "playerCardUIs", FindChildRecursive(battlePanel, "PlayerHand_Row"), 2, warnings);

            // 開牌按鈕
            Transform showdownTrans = FindChildRecursive(battlePanel, "Showdown_Btn");
            SetObjRef(so, "showdownButton", showdownTrans != null ? showdownTrans.GetComponent<Button>() : null, warnings);

            // ItemBar 底下的 3 顆道具按鈕與內部文字
            Transform itemBar = FindChildRecursive(battlePanel, "ItemBar");
            if (itemBar != null)
            {
                List<Button> itemBtns = new List<Button>();
                List<TMP_Text> itemTexts = new List<TMP_Text>();
                for (int i = 0; i < itemBar.childCount; i++)
                {
                    Transform child = itemBar.GetChild(i);
                    Button btn = child.GetComponent<Button>();
                    if (btn != null)
                    {
                        itemBtns.Add(btn);
                        itemTexts.Add(child.GetComponentInChildren<TMP_Text>(true));
                    }
                }

                SetObjectArray(so, "itemSlotButtons", itemBtns);
                SetObjectArray(so, "itemSlotTexts", itemTexts);
            }
            else
            {
                warnings.Add("GameManager: 找不到 ItemBar");
            }

            // InkClothAdjustPanel 與 4 個控制元件
            SetObjRef(so, "inkClothAdjustPanel", inkClothPanel.gameObject, warnings);
            SetObjRef(so, "rankPlusButton", FindChildComponent<Button>(inkClothPanel, "RankPlus_Btn"), warnings);
            SetObjRef(so, "rankMinusButton", FindChildComponent<Button>(inkClothPanel, "RankMinus_Btn"), warnings);
            SetObjRef(so, "cancelItemButton", FindChildComponent<Button>(inkClothPanel, "CancelItem_Btn"), warnings);
            SetObjRef(so, "inkClothHintText", FindChildComponent<TMP_Text>(inkClothPanel, "InkClothHint_Text"), warnings);

            // 修正數值規則（避免腳本欄位替換後被 Unity 預設序列化為 0）
            SetIntIfNonPositive(so, "defaultMaxPlayerHP", 2);
            SetIntValue(so, "bossMaxHP", 2);
            SetIntIfNonPositive(so, "maxInventorySize", 3);
            SetIntIfNonPositive(so, "bossClearGoldReward", 8);
            SetFloatIfNonPositive(so, "abilityResolveDelay", 1.1f);
            SetFloatIfNonPositive(so, "showdownResultDelay", 2.2f);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(gameManager);
        }

        private static void WireLocationManager(
            LocationManager locationManager,
            GameManager gameManager,
            UIManager uiManager,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(locationManager);

            SetObjRef(so, "gameManager", gameManager, warnings);
            SetObjRef(so, "uiManager", uiManager, warnings);

            GameObject shopPanel = FindSceneObjectByName("ShopPanel");
            if (shopPanel != null)
            {
                Transform shopTrans = shopPanel.transform;

                // shopTitleText 為可選（若場景沒有獨立標題文字則留空，shopGoldText 已含標題提示）
                TMP_Text shopTitle = FindChildComponent<TMP_Text>(shopTrans, "ShopTitle_Text");
                if (shopTitle != null)
                {
                    so.FindProperty("shopTitleText").objectReferenceValue = shopTitle;
                }

                SetObjRef(so, "shopGoldText", FindChildComponent<TMP_Text>(shopTrans, "ShopGold_Text"), warnings);
                SetObjRef(so, "healButton", FindChildComponent<Button>(shopTrans, "Heal_Btn"), warnings);
                SetObjRef(so, "leaveShopButton", FindChildComponent<Button>(shopTrans, "LeaveShop_Btn"), warnings);

                Transform shelfRow = FindChildRecursive(shopTrans, "Shelf_Row");
                if (shelfRow != null)
                {
                    List<TMP_Text> names = new List<TMP_Text>();
                    List<TMP_Text> descs = new List<TMP_Text>();
                    List<TMP_Text> prices = new List<TMP_Text>();
                    List<Button> buttons = new List<Button>();

                    for (int i = 0; i < shelfRow.childCount; i++)
                    {
                        Transform slot = shelfRow.GetChild(i);
                        names.Add(FindChildComponent<TMP_Text>(slot, "ItemName_Text"));
                        descs.Add(FindChildComponent<TMP_Text>(slot, "ItemDesc_Text"));
                        prices.Add(FindChildComponent<TMP_Text>(slot, "Price_Text"));
                        buttons.Add(FindChildComponent<Button>(slot, "Buy_Btn"));
                    }

                    SetObjectArray(so, "slotNameTexts", names);
                    SetObjectArray(so, "slotDescTexts", descs);
                    SetObjectArray(so, "slotPriceTexts", prices);
                    SetObjectArray(so, "slotButtons", buttons);
                }
                else
                {
                    warnings.Add("LocationManager: 找不到 Shelf_Row");
                }
            }
            else
            {
                warnings.Add("LocationManager: 找不到 ShopPanel");
            }

            GameObject eventPanel = FindSceneObjectByName("EventPanel");
            if (eventPanel != null)
            {
                Transform eventTrans = eventPanel.transform;
                SetObjRef(so, "eventTitleText", FindChildComponent<TMP_Text>(eventTrans, "EventTitle_Text"), warnings);
                SetObjRef(so, "eventDescText", FindChildComponent<TMP_Text>(eventTrans, "EventDesc_Text"), warnings);

                Button optA = FindChildComponent<Button>(eventTrans, "OptionA_Btn");
                Button optB = FindChildComponent<Button>(eventTrans, "OptionB_Btn");
                SetObjRef(so, "optionAButton", optA, warnings);
                SetObjRef(so, "optionAText", optA != null ? optA.GetComponentInChildren<TMP_Text>(true) : null, warnings);
                SetObjRef(so, "optionBButton", optB, warnings);
                SetObjRef(so, "optionBText", optB != null ? optB.GetComponentInChildren<TMP_Text>(true) : null, warnings);
            }
            else
            {
                warnings.Add("LocationManager: 找不到 EventPanel");
            }

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(locationManager);
        }

        private static void WireMapGenerator(
            MapGenerator mapGenerator,
            GameManager gameManager,
            LocationManager locationManager,
            UIManager uiManager,
            List<string> warnings)
        {
            SerializedObject so = new SerializedObject(mapGenerator);

            SetObjRef(so, "gameManager", gameManager, warnings);
            SetObjRef(so, "locationManager", locationManager, warnings);
            SetObjRef(so, "uiManager", uiManager, warnings);

            GameObject floorColumns = FindSceneObjectByName("FloorColumns_Row");
            SetObjRef(so, "floorColumnsRow", floorColumns != null ? floorColumns.transform : null, warnings);

            GameObject mapNodePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(MapNodePrefabPath);
            SetObjRef(so, "mapNodeBtnPrefab", mapNodePrefab, warnings);

            SetObjRef(so, "mapTitleText", FindComponentByName<TMP_Text>("MapTitle_Text"), warnings);

            // 主選單 3 顆按鈕皆可開始遊戲（ShortMode_Btn 為主開始鈕，其餘 2 顆放 additionalStartButtons）
            Button shortBtn = FindComponentByName<Button>("ShortMode_Btn");
            Button mediumBtn = FindComponentByName<Button>("MediumMode_Btn");
            Button longBtn = FindComponentByName<Button>("LongMode_Btn");
            SetObjRef(so, "startGameButton", shortBtn, warnings);

            List<Button> extraStarts = new List<Button>();
            if (mediumBtn != null) extraStarts.Add(mediumBtn);
            if (longBtn != null) extraStarts.Add(longBtn);
            SetObjectArray(so, "additionalStartButtons", extraStarts);

            // 結算重玩鈕
            SetObjRef(so, "restartButton", FindComponentByName<Button>("Restart_Btn"), warnings);

            so.ApplyModifiedProperties();
            EditorUtility.SetDirty(mapGenerator);
        }

        #region Helpers

        private static T GetOrAddComponent<T>(GameObject go) where T : Component
        {
            T comp = go.GetComponent<T>();
            if (comp == null)
            {
                comp = Undo.AddComponent<T>(go);
            }
            return comp;
        }

        private static void SetObjRef(SerializedObject so, string propName, Object value, List<string> warnings)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null)
            {
                warnings.Add($"{so.targetObject.GetType().Name}.{propName} 欄位名稱不存在");
                return;
            }

            if (value == null)
            {
                warnings.Add($"{so.targetObject.GetType().Name}.{propName} 找不到對應物件");
                return;
            }

            prop.objectReferenceValue = value;
        }

        private static void SetObjectArray<T>(SerializedObject so, string propName, List<T> items) where T : Object
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop == null) return;

            prop.arraySize = items.Count;
            for (int i = 0; i < items.Count; i++)
            {
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            }
        }

        private static void SetComponentArrayFromParent<T>(
            SerializedObject so,
            string propName,
            Transform parent,
            int expectedCount,
            List<string> warnings) where T : Component
        {
            if (parent == null)
            {
                warnings.Add($"{so.targetObject.GetType().Name}.{propName} 找不到父容器");
                return;
            }

            List<T> found = new List<T>();
            for (int i = 0; i < parent.childCount; i++)
            {
                T comp = parent.GetChild(i).GetComponent<T>();
                if (comp != null)
                {
                    found.Add(comp);
                }
            }

            if (found.Count < expectedCount)
            {
                warnings.Add($"{so.targetObject.GetType().Name}.{propName} 僅找到 {found.Count}/{expectedCount} 個 {typeof(T).Name}");
            }

            SetObjectArray(so, propName, found);
        }

        private static void SetIntValue(SerializedObject so, string propName, int value)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null) prop.intValue = value;
        }

        private static void SetIntIfNonPositive(SerializedObject so, string propName, int defaultValue)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.intValue <= 0)
            {
                prop.intValue = defaultValue;
            }
        }

        private static void SetFloatIfNonPositive(SerializedObject so, string propName, float defaultValue)
        {
            SerializedProperty prop = so.FindProperty(propName);
            if (prop != null && prop.floatValue <= 0f)
            {
                prop.floatValue = defaultValue;
            }
        }

        private static GameObject FindSceneObjectByName(string targetName)
        {
            Scene activeScene = SceneManager.GetActiveScene();
            GameObject[] roots = activeScene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Transform found = FindChildRecursive(roots[i].transform, targetName);
                if (found != null)
                    return found.gameObject;
            }
            return null;
        }

        private static T FindComponentByName<T>(string targetName) where T : Component
        {
            GameObject go = FindSceneObjectByName(targetName);
            return go != null ? go.GetComponent<T>() : null;
        }

        private static T FindChildComponent<T>(Transform parent, string childName) where T : Component
        {
            Transform found = FindChildRecursive(parent, childName);
            return found != null ? found.GetComponent<T>() : null;
        }

        private static Transform FindChildRecursive(Transform current, string targetName)
        {
            if (current == null) return null;
            if (current.name == targetName) return current;

            for (int i = 0; i < current.childCount; i++)
            {
                Transform result = FindChildRecursive(current.GetChild(i), targetName);
                if (result != null) return result;
            }
            return null;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(go, $"Create {name}");
            return go;
        }

        private static void CreateTMPText(
            string name,
            Transform parent,
            string text,
            TMP_FontAsset font,
            float fontSize,
            Color color,
            TextAlignmentOptions alignment,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetCenteredRect(rt, anchoredPos, sizeDelta);

            TextMeshProUGUI tmp = go.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = alignment;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
        }

        private static void CreateButton(
            string name,
            Transform parent,
            string label,
            TMP_FontAsset font,
            float fontSize,
            Color bgColor,
            Sprite btnSprite,
            Vector2 anchoredPos,
            Vector2 sizeDelta)
        {
            GameObject go = CreateUIObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            SetCenteredRect(rt, anchoredPos, sizeDelta);

            Image img = go.AddComponent<Image>();
            img.sprite = btnSprite;
            img.type = Image.Type.Sliced;
            img.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;

            GameObject textObj = CreateUIObject("Text (TMP)", go.transform);
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(6f, 4f);
            textRect.offsetMax = new Vector2(-6f, -4f);

            TextMeshProUGUI tmp = textObj.AddComponent<TextMeshProUGUI>();
            tmp.text = label;
            if (font != null) tmp.font = font;
            tmp.fontSize = fontSize;
            tmp.color = Color.white;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.Normal;
            tmp.raycastTarget = false;
        }

        private static void SetCenteredRect(RectTransform rt, Vector2 anchoredPos, Vector2 sizeDelta)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = sizeDelta;
        }

        #endregion
    }
}
#endif
