using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.Events;

// HUD, меню и экран результатов на UGUI.
public partial class MarshrutkaGame : MonoBehaviour
{
    static readonly Color PanelBg = new Color(0.05f, 0.07f, 0.12f, 0.88f);
    static readonly Color Gold = new Color(0.965f, 0.757f, 0.357f);
    static readonly Color Wine = new Color(0.55f, 0.16f, 0.22f);
    static readonly Color Cream = new Color(0.95f, 0.92f, 0.85f);
    static readonly Color Muted = new Color(0.57f, 0.64f, 0.74f);

    Sprite uiPanel, whiteS;

    Font GetFont()
    {
        if (font != null) return font;
        font = Font.CreateDynamicFontFromOSFont(new string[] { "Segoe UI", "Segoe UI Symbol", "Arial" }, 20);
        if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        return font;
    }

    RectTransform RT(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    Image Img(Transform parent, string name, Vector2 pos, Vector2 size, Color color,
              bool rightAnchor = false, bool bottomAnchor = false)
    {
        var rt = RT(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.color = color;
        img.sprite = uiPanel;
        img.type = Image.Type.Sliced;
        Vector2 anchor = bottomAnchor ? new Vector2(rightAnchor ? 1f : 0f, 0f) : new Vector2(rightAnchor ? 1f : 0f, 1f);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return img;
    }

    Text Txt(Transform parent, string name, string text, int fontSize, Color color, TextAnchor align,
             Vector2 pos, Vector2 box, bool rightAnchor = false, FontStyle style = FontStyle.Normal)
    {
        var rt = RT(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = GetFont();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        rt.anchorMin = rt.anchorMax = rt.pivot = rightAnchor ? new Vector2(1f, 1f) : new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = box;
        return t;
    }

    Text TxtCenter(Transform parent, string name, string text, int fontSize, Color color, TextAnchor align,
                   float y, Vector2 box, FontStyle style = FontStyle.Normal)
    {
        var rt = RT(name, parent);
        var t = rt.gameObject.AddComponent<Text>();
        t.font = GetFont();
        t.text = text;
        t.fontSize = fontSize;
        t.color = color;
        t.alignment = align;
        t.supportRichText = true;
        t.raycastTarget = false;
        t.fontStyle = style;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = box;
        return t;
    }

    Button Btn(Transform parent, string name, string label, float y, Vector2 size, UnityAction action)
    {
        var rt = RT(name, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = uiPanel;
        img.type = Image.Type.Sliced;
        img.color = Gold;
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(action);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = size;

        var t = TxtCenter(rt, name + "Text", label, 18, new Color(0.13f, 0.08f, 0.02f), TextAnchor.MiddleCenter, 0f, size, FontStyle.Bold);
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        t.rectTransform.offsetMin = Vector2.zero;
        t.rectTransform.offsetMax = Vector2.zero;
        return btn;
    }

    Button RouteBtn(Transform parent, int index, float x, float y, Vector2 size, UnityAction action)
    {
        var route = OmskRoutes.All[index];
        var rt = RT("RouteBtn" + index, parent);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = uiPanel;
        img.type = Image.Type.Sliced;
        img.color = new Color(0.07f, 0.10f, 0.16f, 0.98f);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.onClick.AddListener(action);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(x, y);
        rt.sizeDelta = size;

        int labelSize = route.number.Length >= 4 || route.to.Length > 14 ? 11 : 13;
        var t = TxtCenter(rt, "Label", route.number + "\n" + route.to, labelSize, Cream, TextAnchor.MiddleCenter, 0f, size, FontStyle.Bold);
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        t.rectTransform.offsetMin = Vector2.zero;
        t.rectTransform.offsetMax = Vector2.zero;
        t.lineSpacing = 0.95f;

        routeBtns[index] = btn;
        routeBtnImgs[index] = img;
        routeBtnTexts[index] = t;
        return btn;
    }

    Text StatPanel(Transform parent, string name, string label, Vector2 pos, Vector2 size, out Image panel)
    {
        panel = Img(parent, name, pos, size, PanelBg, true);
        Txt(panel.transform, "Label", label, 9, Muted, TextAnchor.UpperLeft, new Vector2(12f, -8f), new Vector2(size.x - 24f, 13f));
        return Txt(panel.transform, "Value", "", 18, Cream, TextAnchor.UpperLeft, new Vector2(12f, -24f), new Vector2(size.x - 24f, 26f), false, FontStyle.Bold);
    }

    void BuildHud()
    {
        uiPanel = GameArt.RoundedPanel();
        whiteS = GameArt.White();
        GetFont();

        var cgo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvas = cgo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 10;
        var scaler = cgo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;

        if (FindFirstObjectByType<EventSystem>() == null)
            new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        var root = canvas.transform;

        // маршрутный бейдж
        var routePanel = Img(root, "RoutePanel", new Vector2(24f, -22f), new Vector2(330f, 66f), PanelBg);
        var badge = Img(routePanel.transform, "Badge", new Vector2(10f, -8f), new Vector2(50f, 50f), Wine);
        routeBadgeImg = badge;
        var bt = TxtCenter(badge.transform, "Number", "325", 23, new Color(1f, 0.83f, 0.48f), TextAnchor.MiddleCenter, 0f, new Vector2(50f, 50f), FontStyle.Bold);
        routeBadgeText = bt;
        bt.rectTransform.anchorMin = bt.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
        bt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        bt.rectTransform.anchoredPosition = Vector2.zero;

        Txt(routePanel.transform, "Kicker", "МАРШРУТ", 9, Muted, TextAnchor.UpperLeft, new Vector2(72f, -10f), new Vector2(245f, 13f));
        routeNameText = Txt(routePanel.transform, "Route", "ДК ЛОБКОВА → АЧАИР", 13, Gold, TextAnchor.UpperLeft, new Vector2(72f, -27f), new Vector2(250f, 24f), false, FontStyle.Bold);

        // панели статистики
        Image dummy;
        moneyText = StatPanel(root, "MoneyPanel", "КАССА", new Vector2(-483f, -22f), new Vector2(145f, 54f), out dummy);
        paxText = StatPanel(root, "PaxPanel", "ПАССАЖИРЫ", new Vector2(-330f, -22f), new Vector2(145f, 54f), out dummy);
        var fuelPanelImg = Img(root, "FuelPanel", new Vector2(-177f, -22f), new Vector2(145f, 54f), PanelBg, true);
        Txt(fuelPanelImg.transform, "Label", "БЕНЗИН", 9, Muted, TextAnchor.UpperLeft, new Vector2(12f, -8f), new Vector2(120f, 13f));
        var barBg = Img(fuelPanelImg.transform, "BarBg", new Vector2(12f, -34f), new Vector2(120f, 9f), new Color(1f, 1f, 1f, 0.09f));
        var fuelFillRt = RT("Fill", barBg.transform);
        fuelFill = fuelFillRt.gameObject.AddComponent<Image>();
        fuelFill.sprite = whiteS;
        fuelFill.color = Gold;
        fuelFillRt.anchorMin = fuelFillRt.anchorMax = fuelFillRt.pivot = new Vector2(0f, 0.5f);
        fuelFillRt.anchoredPosition = new Vector2(1f, 0f);
        fuelFillRt.sizeDelta = new Vector2(118f, 5f);
        speedText = StatPanel(root, "SpeedPanel", "СКОРОСТЬ", new Vector2(-24f, -22f), new Vector2(145f, 54f), out dummy);

        // список остановок
        var list = Img(root, "StopsPanel", new Vector2(-24f, -84f), new Vector2(218f, 286f), PanelBg, true);
        stopsHeadText = Txt(list.transform, "Head", "ОСТАНОВКИ", 9, Muted, TextAnchor.UpperLeft, new Vector2(12f, -8f), new Vector2(194f, 13f));
        routeText = Txt(list.transform, "RouteList", "", 13, Muted, TextAnchor.UpperLeft, new Vector2(12f, -28f), new Vector2(194f, 224f));
        routeText.lineSpacing = 1.12f;
        var pb = Img(list.transform, "ProgressBg", new Vector2(12f, 12f), new Vector2(194f, 5f), new Color(1f, 1f, 1f, 0.08f), false, true);
        var pfRt = RT("ProgressFill", pb.transform);
        progressFill = pfRt.gameObject.AddComponent<Image>();
        progressFill.sprite = whiteS;
        progressFill.color = Gold;
        pfRt.anchorMin = pfRt.anchorMax = pfRt.pivot = new Vector2(0f, 0.5f);
        pfRt.anchoredPosition = new Vector2(0f, 0f);
        pfRt.sizeDelta = new Vector2(0f, 5f);

        // объявление водителя
        var ann = Img(root, "Announce", new Vector2(24f, -100f), new Vector2(430f, 44f), new Color(0.04f, 0.06f, 0.1f, 0.86f));
        announcePanel = ann.gameObject;
        Img(ann.transform, "Accent", new Vector2(0f, 0f), new Vector2(4f, 44f), Gold);
        announceText = Txt(ann.transform, "Text", "", 16, new Color(1f, 0.9f, 0.69f), TextAnchor.MiddleLeft, new Vector2(16f, -8f), new Vector2(400f, 28f), false, FontStyle.Bold);

        // подсказка
        var hintBg = Img(root, "HintBg", new Vector2(24f, 18f), new Vector2(560f, 32f), new Color(0.02f, 0.04f, 0.08f, 0.55f), false, true);
        hintText = Txt(hintBg.transform, "Hint", "↑ газ · ↓ тормоз · ПРОБЕЛ — остановка · P — пауза", 12, new Color(0.72f, 0.78f, 0.87f), TextAnchor.MiddleLeft, new Vector2(14f, -5f), new Vector2(530f, 22f));

        // всплывающие сообщения
        toastText = TxtCenter(root, "Toast", "", 18, Gold, TextAnchor.MiddleCenter, -215f, new Vector2(620f, 30f), FontStyle.Bold);
        var ts = toastText.gameObject.AddComponent<Shadow>();
        ts.effectColor = new Color(0f, 0f, 0f, 0.8f);
        ts.effectDistance = new Vector2(0f, -2f);

        // вспышка штрафа
        var flashRt = RT("Flash", root);
        flashRt.anchorMin = Vector2.zero;
        flashRt.anchorMax = Vector2.one;
        flashRt.offsetMin = Vector2.zero;
        flashRt.offsetMax = Vector2.zero;
        flashImg = flashRt.gameObject.AddComponent<Image>();
        flashImg.color = new Color(1f, 1f, 1f, 0f);
        flashImg.raycastTarget = false;

        BuildMenu(root);
        BuildResult(root);

        // пауза
        var pause = Img(root, "Pause", new Vector2(0f, 0f), new Vector2(400f, 62f), new Color(0.03f, 0.05f, 0.09f, 0.94f));
        pause.rectTransform.anchorMin = pause.rectTransform.anchorMax = pause.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        pause.rectTransform.anchoredPosition = Vector2.zero;
        var pt = Txt(pause.transform, "Text", "ПАУЗА · P — ПРОДОЛЖИТЬ", 16, Gold, TextAnchor.MiddleCenter, new Vector2(0f, -18f), new Vector2(380f, 26f), false, FontStyle.Bold);
        pt.rectTransform.anchorMin = new Vector2(0f, 0.5f);
        pt.rectTransform.anchorMax = new Vector2(1f, 0.5f);
        pt.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        pt.rectTransform.anchoredPosition = Vector2.zero;
        pt.rectTransform.sizeDelta = new Vector2(-20f, 30f);
        pauseGo = pause.gameObject;
        pauseGo.SetActive(false);
    }

    void BuildMenu(Transform root)
    {
        var menu = Img(root, "Menu", Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.06f, 0.72f));
        var mrt = menu.rectTransform;
        mrt.anchorMin = Vector2.zero;
        mrt.anchorMax = Vector2.one;
        mrt.pivot = new Vector2(0.5f, 0.5f);
        mrt.offsetMin = Vector2.zero;
        mrt.offsetMax = Vector2.zero;
        menuGo = menu.gameObject;

        var card = Img(menu.transform, "Card", Vector2.zero, new Vector2(880f, 510f), new Color(0.055f, 0.09f, 0.15f, 0.98f));
        var crt = card.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
        crt.anchoredPosition = Vector2.zero;
        var outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.965f, 0.757f, 0.357f, 0.45f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        var tape = Img(card.transform, "Tape", Vector2.zero, new Vector2(880f, 6f), Gold);
        tape.rectTransform.anchorMin = new Vector2(0f, 1f);
        tape.rectTransform.pivot = new Vector2(0f, 1f);
        tape.rectTransform.anchoredPosition = new Vector2(0f, 0f);

        TxtCenter(card.transform, "Chip", "ОМСКАЯ ОБЛАСТЬ · 55 RUS · 5 МАРШРУТОВ", 10, Muted, TextAnchor.MiddleCenter, -20f, new Vector2(600f, 16f));
        var title = TxtCenter(card.transform, "Title", "МАРШРУТКА", 58, Gold, TextAnchor.MiddleCenter, -36f, new Vector2(640f, 78f), FontStyle.Bold);
        var tsh = title.gameObject.AddComponent<Shadow>();
        tsh.effectColor = new Color(0f, 0f, 0f, 0.6f);
        tsh.effectDistance = new Vector2(0f, -3f);
        menuRouteLine = TxtCenter(card.transform, "RouteLine", "№ 325 · ДК ЛОБКОВА — АЧАИР", 16, Cream, TextAnchor.MiddleCenter, -118f, new Vector2(800f, 24f), FontStyle.Bold);
        menuDesc = TxtCenter(card.transform, "Desc",
            "Пассажиры входят и выходят на остановках. Тормозите у остановок,\nследите за бензином и не гоните через «лежачих полицейских».",
            13, new Color(0.66f, 0.71f, 0.79f), TextAnchor.MiddleCenter, -152f, new Vector2(780f, 52f));
        TxtCenter(card.transform, "Pick", "ВЫБЕРИТЕ МАРШРУТ · КЛАВИШИ 1–5", 10, Muted, TextAnchor.MiddleCenter, -212f, new Vector2(500f, 16f));

        for (int i = 0; i < OmskRoutes.All.Length; i++)
        {
            int idx = i;
            RouteBtn(card.transform, i, -324f + i * 162f, -234f, new Vector2(150f, 60f), () => SelectRoute(idx));
        }

        startBtn = Btn(card.transform, "Start", "ПОЕХАЛИ ▶", -316f, new Vector2(280f, 52f), StartGame);
        TxtCenter(card.transform, "Controls", "↑ газ   ·   ↓ тормоз   ·   ПРОБЕЛ — остановка   ·   P — пауза",
            12, new Color(0.58f, 0.65f, 0.73f), TextAnchor.MiddleCenter, -382f, new Vector2(620f, 20f));
        menuNote = TxtCenter(card.transform, "Note", "ИГРОВОЙ ПРОТОТИП · 5 МАРШРУТОВ ОМСКОЙ ОБЛАСТИ", 9, new Color(0.37f, 0.43f, 0.52f), TextAnchor.MiddleCenter, -408f, new Vector2(560f, 16f));
        menuGo.SetActive(true);
        UpdateRouteUi();
    }

    void BuildResult(Transform root)
    {
        var res = Img(root, "Result", Vector2.zero, Vector2.zero, new Color(0.02f, 0.03f, 0.06f, 0.78f));
        var rrt = res.rectTransform;
        rrt.anchorMin = Vector2.zero;
        rrt.anchorMax = Vector2.one;
        rrt.pivot = new Vector2(0.5f, 0.5f);
        rrt.offsetMin = Vector2.zero;
        rrt.offsetMax = Vector2.zero;
        resultGo = res.gameObject;

        var card = Img(res.transform, "Card", Vector2.zero, new Vector2(660f, 460f), new Color(0.055f, 0.09f, 0.15f, 0.98f));
        var crt = card.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
        crt.anchoredPosition = Vector2.zero;
        var outline = card.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.965f, 0.757f, 0.357f, 0.45f);
        outline.effectDistance = new Vector2(1.5f, -1.5f);

        var tape = Img(card.transform, "Tape", Vector2.zero, new Vector2(660f, 6f), Gold);
        tape.rectTransform.anchorMin = new Vector2(0f, 1f);
        tape.rectTransform.pivot = new Vector2(0f, 1f);

        resChip = TxtCenter(card.transform, "Chip", "РЕЙС ЗАВЕРШЁН", 10, Muted, TextAnchor.MiddleCenter, -24f, new Vector2(500f, 16f));
        resTitle = TxtCenter(card.transform, "Title", "АЧАИР", 50, Gold, TextAnchor.MiddleCenter, -44f, new Vector2(620f, 62f), FontStyle.Bold);
        var tsh = resTitle.gameObject.AddComponent<Shadow>();
        tsh.effectColor = new Color(0f, 0f, 0f, 0.6f);
        tsh.effectDistance = new Vector2(0f, -3f);
        resSub = TxtCenter(card.transform, "Sub", "", 14, Cream, TextAnchor.MiddleCenter, -110f, new Vector2(600f, 24f));
        resStars = TxtCenter(card.transform, "Stars", "★★★", 30, Gold, TextAnchor.MiddleCenter, -144f, new Vector2(600f, 38f));

        Image p1, p2, p3, p4;
        resMoney = StatPanel(card.transform, "ResMoney", "КАССА", new Vector2(54f, -196f), new Vector2(270f, 48f), out p1);
        resMoney.alignment = TextAnchor.UpperLeft;
        resPax = StatPanel(card.transform, "ResPax", "ПАССАЖИРЫ", new Vector2(336f, -196f), new Vector2(270f, 48f), out p2);
        resFines = StatPanel(card.transform, "ResFines", "ШТРАФЫ", new Vector2(54f, -252f), new Vector2(270f, 48f), out p3);
        resFuel = StatPanel(card.transform, "ResFuel", "БЕНЗИН", new Vector2(336f, -252f), new Vector2(270f, 48f), out p4);
        foreach (var t in new Text[] { resMoney, resPax, resFines, resFuel })
            t.alignment = TextAnchor.UpperRight;

        againBtn = Btn(card.transform, "Again", "ЕЩЁ РЕЙС", -310f, new Vector2(260f, 48f), StartGame);
        Btn(card.transform, "ToMenu", "← СМЕНИТЬ МАРШРУТ", -368f, new Vector2(260f, 42f), BackToMenu);
        resultNoteText = TxtCenter(card.transform, "Note", "МАРШРУТ № 325 · ДК ЛОБКОВА — АЧАИР", 9, new Color(0.37f, 0.43f, 0.52f), TextAnchor.MiddleCenter, -416f, new Vector2(560f, 16f));
        resultGo.SetActive(false);
    }

    void ShowMenu(bool show)
    {
        if (menuGo) menuGo.SetActive(show);
        if (startBtn) startBtn.gameObject.SetActive(show);
        if (show && resultGo) resultGo.SetActive(false);
        if (show && pauseGo) pauseGo.SetActive(false);
        if (show) UpdateRouteUi();
    }

    void ShowResult(bool win, string overTitle = null, string overSub = null)
    {
        if (!resultGo) return;
        resultGo.SetActive(true);
        if (menuGo) menuGo.SetActive(false);

        resChip.text = win ? "РЕЙС ЗАВЕРШЁН" : "РЕЙС ПРОВАЛЕН";
        resTitle.text = win ? currentRoute.to.ToUpperInvariant() : (overTitle ?? "ПРОВАЛ");
        resSub.text = win ? "Вы доехали до конечной «" + currentRoute.to + "». Пассажиры довольны." : (overSub ?? "Рейс не выполнен.");
        
        // Добавляем кнопку "следующий рейс" для проигрыша из-за кассы
        if (!win && overTitle == "КАССА В МИНУСЕ")
        {
            resSub.text += "\n\nНажмите ПРОБЕЛ для следующего рейса";
        }
        
        resStars.gameObject.SetActive(win);
        if (win)
        {
            float maxMoney = Capacity * currentRoute.fare;
            int n = money >= maxMoney * 0.85f ? 3 : (money >= maxMoney * 0.55f ? 2 : 1);
            resStars.text = new string('★', n) + new string('☆', 3 - n);
        }
        resMoney.text = Fmt(money);
        resPax.text = totalPax.ToString();
        resFines.text = Fmt(fines);
        resFuel.text = Mathf.RoundToInt(fuel) + " л";
        if (resultNoteText) resultNoteText.text = "МАРШРУТ № " + currentRoute.number + " · " + currentRoute.UpperTitle;
    }

    void UpdateRouteUi()
    {
        if (currentRoute == null) return;
        if (routeBadgeText)
        {
            routeBadgeText.text = currentRoute.number;
            routeBadgeText.fontSize = currentRoute.number.Length >= 4 ? 17 : 23;
        }
        if (routeBadgeImg) routeBadgeImg.color = currentRoute.color;
        if (routeNameText) routeNameText.text = currentRoute.UpperArrow;
        if (menuRouteLine) menuRouteLine.text = "№ " + currentRoute.number + " · " + currentRoute.UpperTitle;
        if (menuDesc)
            menuDesc.text = currentRoute.blurb + "\nТормозите у остановок, следите за бензином и не гоните.";
        if (menuNote) menuNote.text = currentRoute.district.ToUpperInvariant() + " · ТАРИФ " + currentRoute.fare + " ₽";
        if (resultNoteText) resultNoteText.text = "МАРШРУТ № " + currentRoute.number + " · " + currentRoute.UpperTitle;

        for (int i = 0; i < routeBtnImgs.Length; i++)
        {
            bool selected = i == routeIndex;
            if (routeBtnImgs[i])
                routeBtnImgs[i].color = selected ? currentRoute.color : new Color(0.07f, 0.10f, 0.16f, 0.98f);
            if (routeBtnTexts[i])
                routeBtnTexts[i].color = selected ? new Color(1f, 0.89f, 0.62f) : new Color(0.72f, 0.78f, 0.87f);
        }
    }

    void UpdateHud()
    {
        if (!canvas) return;

        moneyText.text = Fmt(money);
        paxText.text = pax + "/" + Capacity;
        speedText.text = Mathf.RoundToInt(speed / MaxSpeed * 90f) + " <size=12>км/ч</size>";

        float f = Mathf.Clamp01(fuel / tankCapacity);
        fuelFill.rectTransform.sizeDelta = new Vector2(118f * f, 5f);
        fuelFill.color = Color.Lerp(new Color(0.85f, 0.28f, 0.22f), Gold, Mathf.Clamp01(fuel / 7f));

        var fin = stops[stops.Count - 1];
        progressFill.rectTransform.sizeDelta = new Vector2(194f * Mathf.Clamp01(travelled / fin.x), 5f);

        routeText.text = BuildRouteText();
        if (stopsHeadText)
        {
            int passed = 0;
            foreach (var s in stops) if (s.served) passed++;
            stopsHeadText.text = "ОСТАНОВКИ · " + Mathf.Min(passed + 1, stops.Count) + "/" + stops.Count;
        }

        if (announcePanel)
        {
            bool showAnn = state == GameState.Playing || state == GameState.Paused;
            announcePanel.SetActive(showAnn);
            if (showAnn)
            {
                Stop next = null;
                int nextIndex = -1;
                for (int i = 0; i < stops.Count; i++)
                {
                    if (!stops[i].served) { next = stops[i]; nextIndex = i; break; }
                }
                if (next == null)
                {
                    announceText.text = "Конечная — " + currentRoute.to;
                }
                else
                {
                    int exitHere = 0;
                    foreach (int dest in onboardDest) if (dest == nextIndex) exitHere++;
                    string exitHint = exitHere > 0 ? "  ·  выйдут " + exitHere : "";
                    float d = next.x - travelled;
                    if (d >= -1.9f && d <= 1.9f)
                        announceText.text = "Остановка «" + next.name + "»" + exitHint + " — жми ПРОБЕЛ";
                    else
                        announceText.text = "Следующая — " + next.name + exitHint +
                            (d > 2f ? "  ·  " + Mathf.RoundToInt(d * 4f) + " м" : "");
                }
            }
        }
    }

    string BuildRouteText()
    {
        int nextIndex = 0;
        while (nextIndex < stops.Count && stops[nextIndex].served) nextIndex++;

        // Длинные областные рейсы (до 32 остановок) показываем окном вокруг текущей.
        const int window = 13;
        int start = Mathf.Clamp(nextIndex - 2, 0, Mathf.Max(0, stops.Count - window));
        int end = Mathf.Min(stops.Count, start + window);

        string outp = "";
        if (start > 0) outp += "<color=#5F6A7D>… " + start + " ост. позади</color>\n";
        for (int i = start; i < end; i++)
        {
            var s = stops[i];
            if (s.served) outp += "<color=#5F6A7D>✓ " + s.name + "</color>";
            else if (i == nextIndex) outp += "<color=#FFD27A><b>› " + s.name + "</b></color>";
            else outp += "<color=#8B98AD>· " + s.name + "</color>";
            outp += "\n";
        }
        if (end < stops.Count) outp += "<color=#5F6A7D>… ещё " + (stops.Count - end) + " ост.</color>\n";
        return outp;
    }
}
