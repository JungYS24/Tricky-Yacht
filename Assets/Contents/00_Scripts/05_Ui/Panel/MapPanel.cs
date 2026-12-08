using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

// 세로로 스크롤하는 분기 맵입니다. 노드와 점선은 열·층 좌표에 다시 그립니다.
public class MapPanel : MonoBehaviour
{
    public MapNodeView nodePrefab;
    public MapNodeView nodeTemplate;
    public MapIconSet iconSet;
    public ScrollRect scrollRect;
    public RectTransform content;
    public RectTransform lineLayer;
    public RectTransform nodeLayer;
    // 노드 설명 패널(Node_Des). 예전 필드 이름 legend의 씬 연결을 유지한다.
    [FormerlySerializedAs("legend")]
    public RectTransform nodeDes;
    public Button journeyRollButton;
    public Image journeyResultImage;
    // 여정 주사위 보드 이미지(Journey_Result_Slot 배경). 빌드에서는 여기 연결한 값만 쓴다.
    public Sprite journeyBoardSprite;

    const string PlayerMarkerKey = "Icon_Map_Player";

    // 여정 주사위 굴림 결과가 적용된 직후(튜토리얼 안내용)
    public static event System.Action<JourneyRollResult> JourneyRolled;

    DiceManager boundDice;
    Coroutine journeyRollRoutine;
    bool journeyRolling;
    Tween resultPopupTween;
    GameObject resultPopupObject;

    // 칸 배치 간격(px)
    const float ColSpacing = 168f;
    const float RowSpacing = 128f;
    const float LeftPad = 280f;
    const float RightPad = 80f;
    const float BottomPad = 52f;
    const float TopPad = 80f;

    // 길: 선 하나를 Image(Tiled) 하나로 그리고 MapIconSet의 MapPath_* 무늬를 반복해 깐다.
    // 두께(px)는 무늬 높이와 같다. 알파는 기본 길 0.55, 도달 불가 길 0.3.
    const float PathVisitedWidth = 12f;
    const float PathNextWidth = 14f;
    const float PathIdleWidth = 10f;
    const float PathIdleAlpha = 0.55f;
    const float PathUnreachableAlpha = 0.3f;
    const float BossNodeSize = 128f;

    // 배경: 흐린 바이옴 위에 덮는 어둡게(#120A06, 알파 0.55). 흐린 배경을 못 만들면 예전처럼 검게 0.85로 가린다.
    static readonly Color BackdropDimColor = new Color(0x12 / 255f, 0x0A / 255f, 0x06 / 255f, 0.55f);
    static readonly Color FallbackDimColor = new Color(0f, 0f, 0f, 0.85f);

    // 지금 그려 둔 지도. 같은 지도면 길과 칸 버튼을 다시 만들지 않고 상태만 바꾼다.
    MapData builtMap;
    RectTransform builtLineLayer;
    RectTransform builtNodeLayer;
    readonly Dictionary<int, Vector2> nodePositions = new Dictionary<int, Vector2>();
    readonly Dictionary<int, MapNodeView> nodeViews = new Dictionary<int, MapNodeView>();
    readonly Dictionary<(int parent, int child), Image> pathImages = new Dictionary<(int parent, int child), Image>();
    readonly HashSet<int> selectableNodes = new HashSet<int>();
    readonly HashSet<int> reachableNodes = new HashSet<int>();
    readonly HashSet<int> visitedNodes = new HashSet<int>();
    readonly Queue<int> reachQueue = new Queue<int>();

    RawImage backdrop;
    AspectRatioFitter backdropFitter;
    RenderTexture backdropTexture;
    Sprite backdropSource;

    public void Hide()
    {
        StopJourneyRoll();
        ReleaseBackdrop();
        gameObject.SetActive(false);
    }

    public void Show(DiceManager diceManager)
    {
        StopJourneyRoll();
        boundDice = diceManager;
        gameObject.SetActive(true);
        // 지도 굴리기는 전투 굴리기 모양을 쓰고 오른쪽 하단에 둔다.
        var combatUi = diceManager != null ? diceManager.ui : null;
        Button combatRoll = combatUi != null ? combatUi.rollButton : null;
        RectTransform bottomAction = combatUi != null && combatUi.finishButton != null
            ? (RectTransform)combatUi.finishButton.transform
            : null;
        MapUiHierarchy.EnsureMap(this, combatRoll, bottomAction);
        RefreshBackdrop(diceManager);
        Rebuild(diceManager);
    }

    // 지도 패널 맨 뒤(MapDim 뒤)에 흐린 바이옴 배경을 깐다. MapRoot는 HUD보다 뒤에 있으므로 버튼·HUD는 흐려지지 않는다.
    // 바이옴 그림이 바뀔 때만 다시 만들고, 지도를 닫으면 해제한다.
    void RefreshBackdrop(DiceManager diceManager)
    {
        RectTransform root = transform as RectTransform;
        if (root == null) return;
        BiomeDataSO biome = diceManager != null && diceManager.stageProgression != null ? diceManager.stageProgression.currentBiome : null;
        Sprite source = biome != null ? biome.backgroundImage : null;
        if (source != backdropSource || backdropTexture == null)
        {
            ReleaseBackdrop();
            backdropTexture = MapBackdropBlur.Create(source);
            backdropSource = backdropTexture != null ? source : null;
        }

        if (backdrop == null)
        {
            Transform found = root.Find("MapBackdrop");
            GameObject go = found != null ? found.gameObject : new GameObject("MapBackdrop", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            if (found == null) go.transform.SetParent(root, false);
            backdrop = go.GetComponent<RawImage>();
            backdropFitter = go.GetComponent<AspectRatioFitter>();
            backdrop.raycastTarget = false;
            backdrop.color = Color.white;
        }
        // 화면을 꽉 채우고 넘치는 쪽은 잘라 낸다(바이옴 그림 비율 유지).
        MapUiHierarchy.Stretch(backdrop.rectTransform);
        if (backdropFitter != null)
        {
            backdropFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            if (backdropSource != null)
                backdropFitter.aspectRatio = backdropSource.textureRect.width / Mathf.Max(1f, backdropSource.textureRect.height);
        }
        backdrop.texture = backdropTexture;
        backdrop.enabled = backdropTexture != null;
        backdrop.transform.SetAsFirstSibling();

        // 어둡게: 흐린 배경이 있으면 #120A06·0.55, 없으면 예전처럼 검게 0.85.
        Transform dim = root.Find("MapDim");
        Image dimImage = dim != null ? dim.GetComponent<Image>() : null;
        if (dimImage != null)
        {
            dimImage.color = backdrop.enabled ? BackdropDimColor : FallbackDimColor;
            dim.SetSiblingIndex(backdrop.transform.GetSiblingIndex() + 1);
        }
    }

    void ReleaseBackdrop()
    {
        if (backdrop != null) backdrop.texture = null;
        MapBackdropBlur.Release(ref backdropTexture);
        backdropSource = null;
    }

    public void OnJourneyRoll()
    {
        if (journeyRolling || boundDice == null || !boundDice.CanRollJourney()) return;
        KillResultPopup(); // 팝업이 떠 있는 동안 다시 굴리면 이전 트윈은 끄고 새로 띄운다
        journeyRolling = true;
        if (journeyRollButton != null) journeyRollButton.interactable = false;
        journeyRollRoutine = StartCoroutine(PlayJourneyRoll());
    }

    void Rebuild(DiceManager diceManager)
    {
        if (lineLayer == null || nodeLayer == null || content == null) return;

        MapData map = diceManager.stageProgression.currentMap;
        MapTableData table = diceManager.GetMapTable();
        if (map == null || table == null)
        {
            ClearMap();
            return;
        }

        MapConfig cfg = table.Config;
        FitScrollToBottom();
        float width = LeftPad + RightPad + Mathf.Max(0, cfg.GridWidth - 1) * ColSpacing;
        float height = BottomPad + TopPad + cfg.MaxPathLength * RowSpacing;
        content.sizeDelta = new Vector2(width, height);
        FitLayer(lineLayer, content.sizeDelta);
        FitLayer(nodeLayer, content.sizeDelta);

        // 길과 칸 버튼은 지도가 바뀔 때만 새로 만든다. 같은 지도면 칸·길 상태(갈 수 있음·현재·방문)만 바꾼다.
        if (NeedsBuild(map))
            BuildMap(map);
        RefreshNodes(diceManager, map, table);

        RefreshNodeDes(table);
        PlaceNodeDes();
        RefreshJourneyChrome(diceManager);
        Canvas.ForceUpdateCanvases();
        FocusOnPlayer(diceManager, nodePositions);
    }

    bool NeedsBuild(MapData map)
    {
        if (map != builtMap || lineLayer != builtLineLayer || nodeLayer != builtNodeLayer) return true;
        if (nodeViews.Count != map.nodes.Count) return true;
        // 다른 곳에서 칸 버튼이 지워졌으면 다시 만든다.
        foreach (KeyValuePair<int, MapNodeView> pair in nodeViews)
        {
            if (pair.Value == null) return true;
        }
        return false;
    }

    void ClearMap()
    {
        ClearChildren(lineLayer);
        ClearChildren(nodeLayer);
        nodeViews.Clear();
        nodePositions.Clear();
        pathImages.Clear();
        builtMap = null;
    }

    // 지도 한 장의 칸 위치, 길, 칸 버튼을 만든다. 칸 위치의 흔들림은 시드로 정해져 매번 같다.
    void BuildMap(MapData map)
    {
        ClearMap();
        builtMap = map;
        builtLineLayer = lineLayer;
        builtNodeLayer = nodeLayer;

        for (int i = 0; i < map.nodes.Count; i++)
        {
            MapNode node = map.nodes[i];
            var jitter = new System.Random(map.seed + node.id * 17);
            float jx = ((float)jitter.NextDouble() * 2f - 1f) * 16f;
            float jy = ((float)jitter.NextDouble() * 2f - 1f) * 10f;
            nodePositions[node.id] = new Vector2(LeftPad + node.col * ColSpacing + jx, BottomPad + node.row * RowSpacing + jy);
        }

        for (int i = 0; i < map.nodes.Count; i++)
        {
            MapNode node = map.nodes[i];
            for (int c = 0; c < node.children.Count; c++)
            {
                int childId = node.children[c];
                if (!nodePositions.ContainsKey(childId)) continue;
                Image path = DrawPath(nodePositions[node.id], nodePositions[childId]);
                if (path != null) pathImages[(node.id, childId)] = path;
            }
        }

        for (int i = 0; i < map.nodes.Count; i++)
        {
            MapNode node = map.nodes[i];
            nodeViews[node.id] = CreateNode(nodePositions[node.id]);
        }
    }

    MapNodeView CreateNode(Vector2 position)
    {
        MapNodeView source = nodeTemplate != null ? nodeTemplate : nodePrefab;
        MapNodeView view = source != null
            ? Instantiate(source, nodeLayer)
            : CreateRuntimeNode();
        view.gameObject.SetActive(true);
        var rect = view.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(MapNodeView.NodeSize, MapNodeView.NodeSize);
        rect.anchoredPosition = position;
        return view;
    }

    // 칸 버튼마다 그림·상태(기본·선택 가능·현재·지나옴·도달 불가)를 다시 입히고, 길 상태도 다시 매긴다.
    void RefreshNodes(DiceManager diceManager, MapData map, MapTableData table)
    {
        StageManager stage = diceManager.stageProgression;
        diceManager.MapFlow.CollectSelectableNodes(selectableNodes);
        int currentId = stage.currentNodeId;
        visitedNodes.Clear();
        AddAll(visitedNodes, stage.visitedNodeIds);
        AddAll(visitedNodes, stage.passedNodeIds);
        CollectReachable(map, currentId);

        Sprite playerMarker = PlayerMarker();
        Sprite nextRingSprite = iconSet != null ? iconSet.nextRing : null;
        Sprite currentRingSprite = iconSet != null ? iconSet.currentRing : null;
        for (int i = 0; i < map.nodes.Count; i++)
        {
            MapNode node = map.nodes[i];
            if (!nodeViews.TryGetValue(node.id, out MapNodeView view) || view == null) continue;

            MapNodeTypeRow rule = table.GetNodeRule(node.type);
            string iconKey = rule != null ? rule.Icon_Key : null;
            Color tint = Color.white;
            Sprite sprite = null;
            if (iconSet != null)
                sprite = iconSet.GetSprite(iconKey, out tint);
            bool selectable = selectableNodes.Contains(node.id);
            bool current = node.id == currentId;
            bool visited = visitedNodes.Contains(node.id);
            bool unreachable = IsUnreachable(node.id, currentId);
            // 보스 칸은 128(다른 칸과 도트 밀도가 같은 ×2 그림). 고리도 칸 크기에 비례한다.
            float size = node.type == MapNodeType.Boss ? BossNodeSize : MapNodeView.NodeSize;
            view.SetOverlaySprites(nextRingSprite, currentRingSprite);
            view.Bind(diceManager, node.id, sprite, tint, selectable, current, visited, unreachable, size);
            if (current)
                view.SetCurrentMarker(playerMarker);
        }
        RefreshPaths(map, currentId);
    }

    // 현재 위치 말: 고른 캐릭터의 말(Icon_Map_Player_{ID}), 없으면 기본 말(Icon_Map_Player).
    Sprite PlayerMarker()
    {
        if (iconSet == null) return null;
        string id = CharacterStatus.Selected != null ? CharacterStatus.Selected.Id : null;
        if (!string.IsNullOrEmpty(id))
        {
            string key = PlayerMarkerKey + "_" + id;
            if (iconSet.HasSprite(key)) return iconSet.GetSprite(key, out _);
        }
        return iconSet.GetSprite(PlayerMarkerKey, out _);
    }

    // 현재 칸에서 자식 길을 따라 앞으로 갈 수 있는 칸. 현재 칸이 없으면(출발 전) 모든 칸이 갈 수 있다.
    void CollectReachable(MapData map, int currentId)
    {
        reachableNodes.Clear();
        reachQueue.Clear();
        if (currentId < 0) return;
        reachQueue.Enqueue(currentId);
        while (reachQueue.Count > 0)
        {
            MapNode node = FindNode(map, reachQueue.Dequeue());
            if (node == null) continue;
            for (int c = 0; c < node.children.Count; c++)
            {
                if (reachableNodes.Add(node.children[c]))
                    reachQueue.Enqueue(node.children[c]);
            }
        }
    }

    // 도달 불가: 지나온 칸·현재 칸이 아니고, 현재 칸에서 앞으로도 갈 수 없는 칸.
    bool IsUnreachable(int nodeId, int currentId)
    {
        if (currentId < 0 || nodeId == currentId) return false;
        if (visitedNodes.Contains(nodeId) || selectableNodes.Contains(nodeId)) return false;
        return !reachableNodes.Contains(nodeId);
    }

    // 길 상태: 지나온 길 > 갈 수 있는 길 > 도달 불가 길 > 기본 길 순으로 정한다.
    void RefreshPaths(MapData map, int currentId)
    {
        foreach (KeyValuePair<(int parent, int child), Image> pair in pathImages)
        {
            Image image = pair.Value;
            if (image == null) continue;
            int parent = pair.Key.parent;
            int child = pair.Key.child;
            bool parentVisited = visitedNodes.Contains(parent);
            bool childVisited = visitedNodes.Contains(child) || child == currentId;
            Sprite sprite;
            float width;
            float alpha = 1f;
            if (parentVisited && childVisited)
            {
                sprite = iconSet != null ? iconSet.pathVisited : null;
                width = PathVisitedWidth;
            }
            else if (parent == currentId && selectableNodes.Contains(child))
            {
                sprite = iconSet != null ? iconSet.pathNext : null;
                width = PathNextWidth;
            }
            else
            {
                sprite = iconSet != null ? iconSet.pathIdle : null;
                width = PathIdleWidth;
                alpha = IsUnreachable(parent, currentId) ? PathUnreachableAlpha : PathIdleAlpha;
            }
            ApplyPathStyle(image, sprite, width, alpha);
        }
    }

    void ApplyPathStyle(Image image, Sprite sprite, float width, float alpha)
    {
        RectTransform rect = image.rectTransform;
        rect.sizeDelta = new Vector2(rect.sizeDelta.x, width);
        image.sprite = sprite;
        image.type = Image.Type.Tiled;
        // 무늬 한 칸이 화면에서 원본 픽셀 크기 그대로 깔리도록 캔버스 기준 PPU에 맞춘다.
        Canvas canvas = image.canvas;
        float referencePpu = canvas != null ? canvas.referencePixelsPerUnit : 100f;
        float spritePpu = sprite != null ? sprite.pixelsPerUnit : 100f;
        image.pixelsPerUnitMultiplier = referencePpu / Mathf.Max(0.01f, spritePpu);
        image.color = new Color(1f, 1f, 1f, alpha);
    }

    // 튜토리얼 강조용(읽기만 한다): 지금 고를 수 있는 칸 중 지도 화면 안에 보이는 칸 버튼을 into에 더한다.
    // combatOnly면 전투 칸(MapTableData.IsCombatNode)만 더한다.
    public void CollectSelectableNodeRects(List<RectTransform> into, bool combatOnly)
    {
        if (into == null || builtMap == null || !isActiveAndEnabled) return;
        RectTransform viewport = scrollRect == null ? null
            : scrollRect.viewport != null ? scrollRect.viewport : scrollRect.transform as RectTransform;
        foreach (int id in selectableNodes)
        {
            if (!nodeViews.TryGetValue(id, out MapNodeView view) || view == null || !view.gameObject.activeInHierarchy) continue;
            if (combatOnly)
            {
                MapNode node = FindNode(builtMap, id);
                if (node == null || !MapTableData.IsCombatNode(node.type)) continue;
            }
            RectTransform rect = view.transform as RectTransform;
            if (rect == null) continue;
            // 스크롤로 화면 밖에 나간 칸은 빼고 모은다(강조 테두리가 지도 밖에 떠 보이지 않게)
            if (viewport != null)
            {
                Vector3 center = viewport.InverseTransformPoint(rect.TransformPoint(rect.rect.center));
                if (!viewport.rect.Contains(center)) continue;
            }
            into.Add(rect);
        }
    }

    static MapNode FindNode(MapData map, int id)
    {
        for (int i = 0; i < map.nodes.Count; i++)
        {
            if (map.nodes[i].id == id) return map.nodes[i];
        }
        return null;
    }

    static void AddAll(HashSet<int> target, List<int> ids)
    {
        if (ids == null) return;
        for (int i = 0; i < ids.Count; i++) target.Add(ids[i]);
    }

    MapNodeView CreateRuntimeNode()
    {
        var go = new GameObject("MapNode", typeof(RectTransform), typeof(Image), typeof(Button), typeof(MapNodeView));
        go.transform.SetParent(nodeLayer, false);
        var icon = go.GetComponent<Image>();
        icon.color = Color.white;
        var button = go.GetComponent<Button>();
        button.targetGraphic = icon;

        var ringGo = new GameObject("Ring", typeof(RectTransform), typeof(Image));
        ringGo.transform.SetParent(go.transform, false);
        var ringRect = ringGo.GetComponent<RectTransform>();
        MapUiHierarchy.Stretch(ringRect);
        ringRect.offsetMin = new Vector2(-8f, -8f);
        ringRect.offsetMax = new Vector2(8f, 8f);
        var ring = ringGo.GetComponent<Image>();
        ring.raycastTarget = false;
        ring.color = new Color(1f, 0.92f, 0.4f, 0.9f);
        ring.transform.SetAsFirstSibling();

        var view = go.GetComponent<MapNodeView>();
        view.button = button;
        view.icon = icon;
        view.ring = ring;
        return view;
    }

    void RefreshNodeDes(MapTableData table)
    {
        if (nodeDes == null || table == null) return;
        for (int i = 0; i < MapLegend.Retired.Length; i++)
        {
            Transform retired = nodeDes.Find(MapLegend.Retired[i]);
            if (retired != null) retired.gameObject.SetActive(false);
        }
        for (int i = 0; i < MapLegend.Names.Length; i++)
        {
            Transform item = nodeDes.Find(MapLegend.Names[i]);
            if (item == null) continue;
            item.gameObject.SetActive(true);
            MapNodeTypeRow rule = table.GetNodeRule(MapLegend.Types[i]);
            string iconKey = rule != null ? rule.Icon_Key : null;
            Sprite sprite = iconSet != null ? iconSet.GetSprite(iconKey, out _) : null;
            Image icon = item.Find("Icon") != null ? item.Find("Icon").GetComponent<Image>() : null;
            if (icon != null && sprite != null)
            {
                icon.sprite = sprite;
                icon.color = Color.white;
                icon.preserveAspect = true;
            }
            Text label = item.Find("Label") != null ? item.Find("Label").GetComponent<Text>() : null;
            if (label != null) label.text = MapLegend.LabelFor(table, MapLegend.Types[i]);
        }
    }

    void FocusOnPlayer(DiceManager diceManager, Dictionary<int, Vector2> positions)
    {
        if (scrollRect == null || content == null) return;
        float targetY = 0f;
        bool found = false;
        int currentId = diceManager.stageProgression.currentNodeId;
        if (currentId >= 0 && positions.ContainsKey(currentId))
        {
            targetY = positions[currentId].y;
            found = true;
        }
        else
        {
            MapData map = diceManager.stageProgression.currentMap;
            for (int i = 0; i < map.nodes.Count; i++)
            {
                MapNode node = map.nodes[i];
                if (node.row != 0 || !positions.ContainsKey(node.id)) continue;
                if (!found || positions[node.id].y < targetY)
                {
                    targetY = positions[node.id].y;
                    found = true;
                }
            }
        }
        if (!found)
        {
            scrollRect.verticalNormalizedPosition = 0f;
            return;
        }

        RectTransform viewport = scrollRect.viewport != null ? scrollRect.viewport : scrollRect.transform as RectTransform;
        float viewHeight = viewport != null ? viewport.rect.height : 0f;
        float scrollable = content.rect.height - viewHeight;
        if (scrollable <= 1f)
        {
            scrollRect.verticalNormalizedPosition = 0f;
            return;
        }
        float bottom = Mathf.Max(0f, targetY - 100f);
        scrollRect.verticalNormalizedPosition = Mathf.Clamp01(bottom / scrollable);
    }

    void FitScrollToBottom()
    {
        if (scrollRect == null) return;
        RectTransform viewport = scrollRect.transform as RectTransform;
        if (viewport == null) return;
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.pivot = new Vector2(0.5f, 0.5f);
        Vector2 min = viewport.offsetMin;
        Vector2 max = viewport.offsetMax;
        min.x = 205f;
        max.x = -157f;
        viewport.offsetMin = min;
        viewport.offsetMax = max;
    }

    // 노드 설명 패널: 오른쪽 위에 두고, 항목은 MapLegend 순서대로 위에서 아래로 쌓는다.
    // 패널 위치는 설정 버튼(Setting_BTN) 바로 아래로 MapUiHierarchy가 맞춘다.
    void PlaceNodeDes()
    {
        if (nodeDes == null) return;
        nodeDes.anchorMin = new Vector2(1f, 1f);
        nodeDes.anchorMax = new Vector2(1f, 1f);
        nodeDes.pivot = new Vector2(1f, 1f);
        const float rowStep = 42f;
        int shown = 0;
        for (int i = 0; i < MapLegend.Names.Length; i++)
        {
            Transform item = nodeDes.Find(MapLegend.Names[i]);
            if (item == null) continue;
            item.gameObject.SetActive(true);
            RectTransform rect = item as RectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(-16f, 40f);
            rect.anchoredPosition = new Vector2(8f, -(8f + shown * rowStep));
            shown++;
        }
        nodeDes.sizeDelta = new Vector2(240f, 16f + shown * rowStep);
        MapUiHierarchy.PlaceNodeDesBelowSetting(nodeDes, ref settingButton);
    }

    // 노드 설명창 위치 기준인 설정 버튼. 처음 한 번 찾아 기억하고, 사라지면 다시 찾는다.
    RectTransform settingButton;

    void RefreshJourneyChrome(DiceManager diceManager)
    {
        if (journeyRollButton != null)
        {
            Text label = journeyRollButton.GetComponentInChildren<Text>();
            if (label != null)
                label.text = LocalizationManager.GetUi("UI_MAP_JOURNEY_ROLL", "굴리기");
            journeyRollButton.interactable = !journeyRolling && diceManager.CanRollJourney();
        }
        if (journeyRolling) return;
        int pending = diceManager.stageProgression.pendingJourneyMove;
        if (pending > 0)
        {
            // 대기 중인 이동 칸 수는 면 번호(1~3)와 같으므로 그 면 스프라이트를 다시 보여 준다.
            Sprite pendingFace = diceManager.GetJourneyFaceSprite(diceManager.GetJourneyDiceData(), pending - 1);
            SetJourneyResult(pendingFace);
        }
        else
            SetJourneyResult(null);
    }

    // 결과 슬롯: 보드 위에 굴린 면 스프라이트만 크게 보여 준다. 스프라이트가 없으면 면 이미지를 끈다.
    void SetJourneyResult(Sprite face)
    {
        if (journeyResultImage == null) return;
        journeyResultImage.sprite = face;
        journeyResultImage.enabled = face != null;
    }

    IEnumerator PlayJourneyRoll()
    {
        journeyRolling = true;
        if (journeyRollButton != null) journeyRollButton.interactable = false;
        Sfx.Play(SfxId.Journey_Roll);
        MapTableData table = boundDice != null ? boundDice.GetMapTable() : null;
        float seconds = table != null ? Mathf.Max(0.05f, table.Config.JourneyRollSeconds) : 0.5f;
        float elapsed = 0f;
        // 굴리는 동안 여정 주사위의 면 스프라이트를 빠르게 바꿔 보여 준다.
        const float faceSwapInterval = 0.06f;
        float swapTimer = faceSwapInterval;
        while (elapsed < seconds)
        {
            swapTimer += Time.unscaledDeltaTime;
            if (boundDice != null && swapTimer >= faceSwapInterval)
            {
                swapTimer = 0f;
                SetJourneyResult(boundDice.RandomJourneyFaceSprite());
            }
            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        bool move = false;
        int applied = 0;
        bool flyGold = false;
        JourneyRollResult result = default;
        if (boundDice != null)
        {
            result = boundDice.RollJourneyFace();
            // 코인이면 화면 골드 숫자는 코인 날아가기 연출이 올린다(연출을 쓸 수 있을 때만, 실제 골드는 바로 오른다).
            flyGold = result.outcome == JourneyOutcome.Gold && CoinFlyFeedback.CanPlay(boundDice.shopManager);
            move = boundDice.ApplyJourneyResult(result, out applied, flyGold);
        }
        journeyRolling = false;
        journeyRollRoutine = null;
        if (boundDice == null) yield break;

        SetJourneyResult(result.faceSprite);
        PlayJourneyOutcomeFeedback(result, applied, flyGold);
        JourneyRolled?.Invoke(result);
        if (move)
            Rebuild(boundDice);
        else if (journeyRollButton != null)
            journeyRollButton.interactable = boundDice.CanRollJourney();
    }

    void StopJourneyRoll()
    {
        if (journeyRollRoutine != null)
            StopCoroutine(journeyRollRoutine);
        journeyRollRoutine = null;
        journeyRolling = false;
        KillResultPopup();
    }

    // 해골·하트·코인 결과 연출. 이동 눈은 연출 없이 둔다. 숫자는 실제로 적용된 값이다.
    void PlayJourneyOutcomeFeedback(JourneyRollResult result, int applied, bool flyGold)
    {
        switch (result.outcome)
        {
            case JourneyOutcome.Damage:
                // 해골: 검정 글씨에 흰 아웃라인. 화면 붉어짐과 피격음은 DiceManager가 이미 재생했다.
                if (applied > 0) ShowResultPopup("-" + applied, Color.black, new Color(1f, 1f, 1f, 0.95f));
                break;
            case JourneyOutcome.Heal:
                if (applied > 0) ShowResultPopup("+" + applied, new Color(0.95f, 0.2f, 0.2f, 1f), new Color(0.1f, 0.03f, 0.03f, 0.95f));
                break;
            case JourneyOutcome.Gold:
                if (applied > 0)
                {
                    ShowResultPopup("+" + applied, new Color(1f, 0.86f, 0.15f, 1f), new Color(0.15f, 0.1f, 0f, 0.95f));
                    // 코인 아이콘이 주사위 면 위치에서 튀어나와 골드 패널로 날아간다(눈 값만큼).
                    if (flyGold && journeyResultImage != null)
                        CoinFlyFeedback.Play(journeyResultImage.transform.position, Mathf.Max(1, result.pips), applied);
                    else if (flyGold)
                        CoinFlyFeedback.RefreshCounter(boundDice.shopManager);
                }
                else if (flyGold)
                    CoinFlyFeedback.RefreshCounter(boundDice.shopManager);
                break;
        }
    }

    // 주사위 면 바로 위에 숫자를 띄운다. 0.35초 동안 0.6→1.15→1 크기로 커지며 60px 위로 올라가고, 0.25초 페이드아웃 뒤 지운다.
    void ShowResultPopup(string message, Color textColor, Color outlineColor)
    {
        KillResultPopup();
        if (journeyResultImage == null) return;

        Transform slot = journeyResultImage.transform.parent;
        var go = new GameObject("Journey_Result_Popup", typeof(RectTransform), typeof(Text));
        go.transform.SetParent(slot, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(260f, 80f);
        RectTransform faceRect = journeyResultImage.rectTransform;
        float startY = faceRect.anchoredPosition.y + faceRect.sizeDelta.y * 0.5f + 36f;
        rect.anchoredPosition = new Vector2(0f, startY);
        rect.localScale = Vector3.one * 0.6f;

        Text text = go.GetComponent<Text>();
        text.font = MapUiHierarchy.BuiltinFont();
        text.fontSize = 56;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.horizontalOverflow = HorizontalWrapMode.Overflow;
        text.verticalOverflow = VerticalWrapMode.Overflow;
        text.raycastTarget = false;
        text.color = textColor;
        text.text = message;

        // 보드 위에서도 읽히도록 어두운(또는 밝은) 아웃라인을 넣는다. 글자 알파를 따라 같이 사라진다.
        Outline outline = go.AddComponent<Outline>();
        outline.effectColor = outlineColor;
        outline.effectDistance = new Vector2(3f, -3f);

        resultPopupObject = go;
        resultPopupTween = DOTween.Sequence().SetUpdate(true).SetLink(go);
        var seq = (Sequence)resultPopupTween;
        seq.Append(rect.DOScale(1.15f, 0.2f).SetEase(Ease.OutQuad));
        seq.Append(rect.DOScale(1f, 0.15f).SetEase(Ease.InOutQuad));
        seq.Insert(0f, rect.DOAnchorPosY(startY + 60f, 0.35f).SetEase(Ease.OutQuad));
        seq.Append(text.DOFade(0f, 0.25f));
        seq.OnComplete(() =>
        {
            if (go != null) Destroy(go);
            if (resultPopupObject == go) resultPopupObject = null;
            resultPopupTween = null;
        });
    }

    void KillResultPopup()
    {
        if (resultPopupTween != null && resultPopupTween.IsActive()) resultPopupTween.Kill();
        resultPopupTween = null;
        if (resultPopupObject != null) Destroy(resultPopupObject);
        resultPopupObject = null;
    }

    void OnDisable()
    {
        KillResultPopup();
        ReleaseBackdrop();
    }

    // 흐린 배경 RenderTexture는 씬이 바뀌어도 자동으로 지워지지 않을 수 있어 직접 지운다.
    void OnDestroy()
    {
        ReleaseBackdrop();
    }

    // 두 칸 사이 길. 선 하나를 이미지 하나(Tiled)로 둔다. 무늬·두께·알파는 RefreshPaths가 상태에 맞춰 입힌다.
    // 길 레이어(Lines)는 노드 레이어(Nodes)보다 앞 형제라 칸 뒤에 그려진다.
    Image DrawPath(Vector2 from, Vector2 to)
    {
        Vector2 delta = to - from;
        float distance = delta.magnitude;
        if (distance < 1f) return null;

        var go = new GameObject("Line", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(lineLayer, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = new Vector2(0f, 0.5f);
        rect.anchoredPosition = from;
        rect.sizeDelta = new Vector2(distance, PathIdleWidth);
        rect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        var image = go.GetComponent<Image>();
        image.type = Image.Type.Tiled;
        image.raycastTarget = false;
        return image;
    }

    static void ClearChildren(Transform parent)
    {
        if (parent == null) return;
        for (int i = parent.childCount - 1; i >= 0; i--)
            Destroy(parent.GetChild(i).gameObject);
    }

    static void FitLayer(RectTransform layer, Vector2 size)
    {
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.zero;
        layer.pivot = Vector2.zero;
        layer.anchoredPosition = Vector2.zero;
        layer.sizeDelta = size;
        layer.localScale = Vector3.one;
    }

}
