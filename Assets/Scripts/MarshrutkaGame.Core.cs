using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Основной цикл игры: маршрут, физика, остановки, штрафы, HUD.
public partial class MarshrutkaGame : MonoBehaviour
{
    public const int Capacity = 13;

    const float MaxSpeed = 14f;
    const float Accel = 6.5f;
    const float BrakePower = 22f;
    const float Friction = 2.2f;

    // ── Фазы старта ──────────────────────────────────────────────────────────
    enum StartPhase { None, NeedFuel, Driving }
    StartPhase startPhase = StartPhase.None;

    // ── Заправки ─────────────────────────────────────────────────────────────
    class GasStation
    {
        public float x;          // позиция вдоль маршрута
        public GameObject go;
        public bool used;        // уже заправлялся здесь в этом рейсе
        public bool canEnter;    // можно заехать на заправку
        public bool entered;    // игрок заехал на заправку
    }
    List<GasStation> gasStations = new List<GasStation>();

    bool nearStation;            // рядом с заправкой
    GasStation nearestStation;
    bool refueling;              // идёт анимация заправки
    float refuelProgress;        // 0..1
    Text refuelHintText;         // подсказка «F — подъехать к заправке»
    Text refuelBarText;          // прогресс заправки
    bool approachingStation;     // игрок приближается к заправке
    bool atPump;                 // игрок у колонки
    float fuelPrice = 35f;       // цена за литр
    float tankCapacity = 20f;    // всего литров в баке
    float litersToAdd = 0f;      // сколько литров заправлять
    bool showRefuelWindow;       // показать окно заправки

    class Stop
    {
        public string name;
        public float x;
        public int baseWaiting;
        public int waiting;
        public bool served;
        public GameObject root;
        public List<GameObject> people = new List<GameObject>();
        // Анимация ходьбы людей к автобусу
        public bool walkingToward;
        public List<Vector3> peopleHomePos = new List<Vector3>();
    }

    class Hazard
    {
        public float x;
        public int type; // 0 — лежачий полицейский, 1 — камера
        public bool passed;
        public GameObject go;
    }

    class CloudRef
    {
        public Transform tr;
        public float speed;
        public float baseY;
        public float phase;
    }

    enum GameState { Menu, RouteSelect, Playing, Paused, Win, Lose }

    GameState state = GameState.Menu;

    OmskRoute currentRoute;
    int routeIndex;

    float time;
    float travelled;
    float speed;
    float fuel;
    float money;
    float fines;
    int pax;
    int totalPax;
    // Для каждого пассажира в салоне — индекс остановки, на которой он выйдет.
    List<int> onboardDest = new List<int>();
    float winDelay = -1f;
    float shakeTime;
    float flashTime;
    Color flashColor = Color.white;
    float resultShownAt;

    List<Stop> stops = new List<Stop>();
    List<Hazard> hazards = new List<Hazard>();
    List<CloudRef> clouds = new List<CloudRef>();

    Transform camTr;
    Transform vanRoot;

    Canvas canvas;
    Font font;
    Text moneyText, paxText, speedText, announceText, routeText, hintText, toastText;
    Text routeBadgeText, routeNameText, menuRouteLine, menuDesc, menuNote, resultNoteText, stopsHeadText;
    Image fuelFill, progressFill, flashImg, routeBadgeImg;
    GameObject menuGo, resultGo, pauseGo, hudRoot, announcePanel, routeSelectGo;
    Text resChip, resTitle, resSub, resStars, resMoney, resPax, resFines, resFuel;
    Button startBtn, againBtn;
    Button[] routeBtns = new Button[5];
    Image[] routeBtnImgs = new Image[5];
    Text[] routeBtnTexts = new Text[5];
    float toastLife;
    Color toastColor = Color.white;

    bool autoPilot, autoShot;
    string shotDir;
    float runTime;
    int shots;
    float shotAt = -1f;
    bool firstServeShot, menuShotDone, driveShot;
    bool autoGas, autoBrake;
    int menuShotFrames = -1;

    void Awake()
    {
        Application.targetFrameRate = 60;
        routeIndex = 0;
        currentRoute = OmskRoutes.All[routeIndex];
        BuildCamera();
        BuildArt();
        BuildScene();
        BuildHud();
        ResetRun();
        state = GameState.Menu;
        ShowMenu(true);
        ParseArgs();
    }

    void ParseArgs()
    {
        var args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i] == "-autoshot") { autoPilot = true; autoShot = true; }
            if (args[i] == "-shotdir" && i + 1 < args.Length) shotDir = args[i + 1];
            if (args[i] == "-route" && i + 1 < args.Length)
            {
                int r;
                if (int.TryParse(args[i + 1], out r)) SelectRoute(r - 1);
            }
        }
        if (autoShot && string.IsNullOrEmpty(shotDir))
            shotDir = Path.Combine(Application.persistentDataPath, "shots");
    }

    void SelectRoute(int index)
    {
        if (currentRoute == null) return;
        index = Mathf.Clamp(index, 0, OmskRoutes.All.Length - 1);
        bool changed = index != routeIndex;
        routeIndex = index;
        currentRoute = OmskRoutes.All[index];
        if (changed)
        {
            RebuildRoute();
            ResetRun();
        }
        UpdateRouteUi();
        // Если выбрали маршрут в экране выбора — стартуем
        if (state == GameState.RouteSelect) StartGame();
    }

    void ResetRun()
    {
        speed = 0f;
        travelled = 0f;
        fuel = tankCapacity;  // полный бак 20 литров
        money = -100f;   // −100 ₽ за подвеску в начале рейса
        fines = 100f;    // считается как штраф/расход
        pax = 0;
        totalPax = 0;
        onboardDest.Clear();
        winDelay = -1f;
        toastLife = 0f;
        startPhase = StartPhase.NeedFuel;
        nearStation = false;
        nearestStation = null;
        refueling = false;
        refuelProgress = 0f;
        approachingStation = false;
        atPump = false;
        showRefuelWindow = false;
        litersToAdd = 0f;
        foreach (var gs in gasStations)
        { 
            gs.used = false;
            gs.canEnter = false;
            gs.entered = false;
        }
        foreach (var s in stops)
        {
            s.served = false;
            s.waiting = s.baseWaiting;
            s.walkingToward = false;
            s.peopleHomePos.Clear();
            foreach (var p in s.people) p.SetActive(true);
        }
        foreach (var h in hazards) h.passed = false;
        foreach (var tl in trafficLights) tl.crossed = false;
        foreach (var cw in crosswalks)
        {
            cw.pedActive = false;
            cw.pedTimer = UnityEngine.Random.Range(8f, 20f);
            if (cw.pedRoot) cw.pedRoot.gameObject.SetActive(false);
        }
        firstServeShot = false;
        shotAt = -1f;
        UpdateAllObjects();
    }

    void StartGame()
    {
        if (Time.time - resultShownAt < 0.45f && state != GameState.Menu && state != GameState.RouteSelect) return;
        ResetRun();
        state = GameState.Playing;
        ShowMenu(false);
        if (resultGo) resultGo.SetActive(false);
        if (routeSelectGo) routeSelectGo.SetActive(false);
        pauseGo.SetActive(false);
        startBtn.gameObject.SetActive(false);
        if (announcePanel) announcePanel.SetActive(true);
        // Старт с конечной — нужно доехать до заправки
        Toast("Выезжаем с конечной! Найдите заправку ⛽", new Color(1f, 0.72f, 0.3f));
    }

    void ShowRouteSelect()
    {
        state = GameState.RouteSelect;
        ShowMenu(false);
        if (routeSelectGo) routeSelectGo.SetActive(true);
    }

    void BackToMenu()
    {
        state = GameState.Menu;
        speed = 0f;
        ResetRun();
        ShowMenu(true);
        if (resultGo) resultGo.SetActive(false);
        if (routeSelectGo) routeSelectGo.SetActive(false);
        if (pauseGo) pauseGo.SetActive(false);
    }

    void HandleInput()
    {
        if (state == GameState.Menu)
        {
            // Главный экран — только кнопка «Начать поездку»
        }

        if (state == GameState.RouteSelect)
        {
            if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1)) SelectRoute(0);
            if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2)) SelectRoute(1);
            if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3)) SelectRoute(2);
            if (Input.GetKeyDown(KeyCode.Alpha4) || Input.GetKeyDown(KeyCode.Keypad4)) SelectRoute(3);
            if (Input.GetKeyDown(KeyCode.Alpha5) || Input.GetKeyDown(KeyCode.Keypad5)) SelectRoute(4);
        }

        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
        {
            if (state == GameState.RouteSelect) StartGame();
            else if (state == GameState.Win || state == GameState.Lose)
            {
                if (Time.time - resultShownAt > 0.6f) BackToMenu();
            }
            else if (state == GameState.Playing) TryServe();
        }

        // F — подъехать к заправке
        if (state == GameState.Playing && Input.GetKeyDown(KeyCode.F))
        {
            TryApproachStation();
        }

        // D — заехать на заправку
        if (state == GameState.Playing && Input.GetKeyDown(KeyCode.D))
        {
            TryEnterStation();
        }

        // Enter — начать заправку
        if (state == GameState.Playing && Input.GetKeyDown(KeyCode.Return) && atPump)
        {
            ShowRefuelWindow();
        }

        if (Input.GetKeyDown(KeyCode.P))
        {
            if (state == GameState.Playing) { state = GameState.Paused; pauseGo.SetActive(true); }
            else if (state == GameState.Paused) { state = GameState.Playing; pauseGo.SetActive(false); }
        }
        // Управление окном заправки
        if (showRefuelWindow)
        {
            UpdateRefuelControls();
        }

        if (Input.GetKeyDown(KeyCode.Escape) && state != GameState.Menu) BackToMenu();
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);
        time += dt;

        if (autoPilot || autoShot) AutoUpdate(dt);
        else HandleInput();

        if (state == GameState.Playing) UpdateDriving(dt);

        UpdateAmbient(dt);
        UpdateObjectsPositions();
        UpdateExtraObjectPositions();
        UpdateTrafficLightColors();
        UpdateCrosswalks(dt);
        UpdateTrafficCars(dt);
        UpdateHud();
        UpdateToast(dt);
        UpdateShots(dt);

        if (shakeTime > 0f) shakeTime -= dt;
        if (flashTime > 0f) flashTime -= dt;
        if (flashImg) flashImg.color = new Color(flashColor.r, flashColor.g, flashColor.b, Mathf.Clamp01(flashTime * 2.2f));
    }

    void LateUpdate()
    {
        if (!camTr) return;
        float m = Mathf.Max(0f, shakeTime) * 0.55f;
        camTr.position = camBasePos + new Vector3(
            (UnityEngine.Random.value - 0.5f) * m,
            (UnityEngine.Random.value - 0.5f) * m,
            0f);
        camTr.LookAt(camLookTarget);
    }

    void UpdateDriving(float dt)
    {
        bool gas = autoPilot ? autoGas : (Input.GetKey(KeyCode.UpArrow) || Input.GetKey(KeyCode.W));
        bool brake = autoPilot ? autoBrake : (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S));

        if (winDelay > 0f)
        {
            winDelay -= dt;
            gas = false;
            brake = true;
            if (winDelay <= 0f) { Win(); return; }
        }

        if (brake) speed = Mathf.MoveTowards(speed, 0f, BrakePower * dt);
        else if (gas) speed = Mathf.MoveTowards(speed, MaxSpeed, Accel * dt);
        else speed = Mathf.MoveTowards(speed, 0f, Friction * dt);

        travelled += speed * dt;

        // Расход бензина: растёт квадратично со скоростью — быстрая езда дорого стоит
        float speedRatio = speed / MaxSpeed;
        fuel -= (0.15f + 0.85f * speedRatio * speedRatio) * currentRoute.fuelRate * dt;

        if (fuel <= 0f)
        {
            fuel = 0f;
            Lose("БЕНЗИН КОНЧИЛСЯ", "Бак пуст. Рейс не выполнен.");
            return;
        }

        // ── Фаза: нужно заправиться перед рейсом ────────────────────────────
        UpdateNearStation();
        // Проверяем состояние заправки

        if (startPhase == StartPhase.NeedFuel)
        {
            // Пока не доехал до первой заправки — остановки не обслуживаем
            foreach (var gs in gasStations)
            {
                if (!gs.used && Mathf.Abs(gs.x - travelled) < 6f)
                {
                    // Первая заправка пройдена — разрешаем рейс
                    startPhase = StartPhase.Driving;
                    Toast("Заправились! Можно начинать рейс. Первая остановка — " + stops[0].name, new Color(0.6f, 1f, 0.5f));
                    break;
                }
            }
        }

        for (int i = 0; i < hazards.Count; i++)
        {
            var h = hazards[i];
            if (!h.passed && travelled >= h.x)
            {
                h.passed = true;
                if (h.type == 0 && speed > 8.5f)
                {
                    money -= 100f; fines += 100f;
                    Toast("Подвеска! −100 ₽", new Color(1f, 0.45f, 0.38f));
                    shakeTime = 0.45f;
                    flashColor = new Color(1f, 0.35f, 0.25f);
                    flashTime = 0.35f;
                }
                else if (h.type == 1 && speed > 11f)
                {
                    money -= 500f; fines += 500f;
                    Toast("Штраф ГИБДД: −500 ₽", new Color(1f, 0.4f, 0.35f));
                    flashColor = Color.white;
                    flashTime = 0.5f;
                }
            }
        }

        // Проверяем светофоры: проезд на красный → штраф 500 ₽
        for (int i = 0; i < trafficLights.Count; i++)
        {
            var tl = trafficLights[i];
            if (!tl.crossed && travelled >= tl.x)
            {
                tl.crossed = true;
                if (TLState(tl) == 2 && speed > 1.5f)
                {
                    money -= 500f; fines += 500f;
                    Toast("Проезд на красный! −500 ₽", new Color(1f, 0.3f, 0.25f));
                    flashColor = new Color(1f, 0.1f, 0.1f);
                    flashTime = 0.5f;
                }
            }
        }

        // Конечная — только если уже начали рейс
        if (startPhase == StartPhase.Driving)
        {
            var fin = stops[stops.Count - 1];
            if (!fin.served && travelled > fin.x + 7f)
            {
                Lose(currentRoute.to.ToUpperInvariant() + " ПОЗАДИ", "Вы проехали конечную остановку «" + currentRoute.to + "». Придётся возвращаться.");
                return;
            }
        }

        UpdatePeopleWalking(dt);
    }

    // ── Заправки ─────────────────────────────────────────────────────────────

    void UpdateNearStation()
    {
        nearStation = false;
        nearestStation = null;
        float best = 7f;
        foreach (var gs in gasStations)
        {
            if (gs.used) continue;
            float d = Mathf.Abs(gs.x - travelled);
            if (d < best) { best = d; nearestStation = gs; nearStation = true; }
        }
    }

    void TryApproachStation()
    {
        if (!nearStation || nearestStation == null) return;
        if (speed > 5f)
        {
            Toast("Сбрось скорость чтобы подъехать к заправке!", new Color(1f, 0.78f, 0.4f));
            return;
        }
        nearestStation.canEnter = true;
        Toast("Нажми D чтобы заехать на заправку", new Color(0.6f, 0.9f, 1f));
    }

    void TryEnterStation()
    {
        if (!nearStation || nearestStation == null || !nearestStation.canEnter) return;
        if (speed > 1.5f)
        {
            Toast("Остановитесь полностью!", new Color(1f, 0.78f, 0.4f));
            return;
        }
        nearestStation.entered = true;
        atPump = true;
        Toast("Вы заехали на заправку. Подъезжайте к колонке и нажмите Enter", new Color(0.6f, 1f, 0.5f));
    }

    void ShowRefuelWindow()
    {
        if (!atPump || nearestStation == null || !nearestStation.entered) return;
        showRefuelWindow = true;
        litersToAdd = 5f; // По умолчанию 5 литров
        Toast("Заправка: 5 литров (175 руб). Нажми Enter для заправки, +/- для изменения", new Color(0.6f, 0.9f, 1f));
    }

    void UpdateRefuelControls()
    {
        if (!showRefuelWindow) return;
        
        // Изменение количества литров
        if (Input.GetKeyDown(KeyCode.Plus) || Input.GetKeyDown(KeyCode.KeypadPlus))
        {
            litersToAdd = Mathf.Min(tankCapacity - fuel, litersToAdd + 1);
            Toast($"Будет заправлено: {litersToAdd} литров ({litersToAdd * fuelPrice} руб)", new Color(0.6f, 0.9f, 1f));
        }
        if (Input.GetKeyDown(KeyCode.Minus) || Input.GetKeyDown(KeyCode.KeypadMinus))
        {
            litersToAdd = Mathf.Max(1, litersToAdd - 1);
            Toast($"Будет заправлено: {litersToAdd} литров ({litersToAdd * fuelPrice} руб)", new Color(0.6f, 0.9f, 1f));
        }
        
        // Завершение заправки
        if (Input.GetKeyDown(KeyCode.Return))
        {
            CompleteRefuel();
        }
    }

    void CompleteRefuel()
    {
        if (!showRefuelWindow) return;
        
        // Рассчитываем стоимость
        float cost = litersToAdd * fuelPrice;
        if (money - cost < 0)
        {
            // Касса ушла в минус - проигрыш
            Lose("КАССА В МИНУСЕ", "У вас недостаточно денег для заправки. Рейс не выполнен.");
            return;
        }
        
        money -= cost;
        fuel = Mathf.Min(tankCapacity, fuel + litersToAdd);
        nearestStation.used = true;
        showRefuelWindow = false;
        atPump = false;
        nearestStation.entered = false;
        nearestStation.canEnter = false;
        Toast($"Заправили {litersToAdd} литров за {cost} руб. Полный бак!", new Color(0.6f, 1f, 0.5f));
    }



    void UpdatePeopleWalking(float dt)
    {
        for (int si = 0; si < stops.Count; si++)
        {
            var s = stops[si];
            if (s.served || s.root == null) continue;

            float dist = Mathf.Abs(s.x - travelled);

            if (dist < 5.5f && speed < 3.5f)
            {
                if (!s.walkingToward)
                {
                    s.walkingToward = true;
                    if (s.peopleHomePos.Count == 0)
                        foreach (var p in s.people)
                            if (p != null) s.peopleHomePos.Add(p.transform.localPosition);
                }

                // Только первый человек идёт к краю дороги — остальные стоят
                for (int pi = 0; pi < s.people.Count; pi++)
                {
                    var p = s.people[pi];
                    if (p == null || !p.activeSelf) continue;
                    if (pi == 0)
                    {
                        // Первый — идёт к автобусу
                        Vector3 cur = p.transform.localPosition;
                        Vector3 target = new Vector3(-1.6f, cur.y, cur.z);
                        p.transform.localPosition = Vector3.MoveTowards(cur, target, dt * 1.2f);
                    }
                    // Остальные остаются на месте
                }
            }
            else if (s.walkingToward && dist >= 5.5f)
            {
                s.walkingToward = false;
                for (int pi = 0; pi < s.people.Count; pi++)
                {
                    var p = s.people[pi];
                    if (p == null || !p.activeSelf) continue;
                    if (pi < s.peopleHomePos.Count)
                        p.transform.localPosition = s.peopleHomePos[pi];
                }
            }
        }
    }

    void TryServe()
    {
        if (state != GameState.Playing || winDelay > 0f) return;
        if (startPhase == StartPhase.NeedFuel)
        {
            Toast("Сначала доедьте до заправки ⛽", new Color(1f, 0.72f, 0.3f));
            return;
        }

        Stop best = null;
        float bestDist = 99f;
        int bestIndex = -1;
        for (int i = 0; i < stops.Count; i++)
        {
            var s = stops[i];
            if (s.served) continue;
            float d = Mathf.Abs(s.x - travelled);
            if (d < bestDist) { bestDist = d; best = s; bestIndex = i; }
        }
        // Расширенная зона: до 5.5 ед. — люди сами подходят к автобусу
        if (best == null || bestDist > 5.5f) return;

        if (speed > 3.2f)
        {
            Toast("Притормози у остановки!", new Color(1f, 0.78f, 0.4f));
            return;
        }

        best.served = true;

        // Сначала выпускаем пассажиров, которым нужна эта остановка.
        int dropped = 0;
        for (int i = onboardDest.Count - 1; i >= 0; i--)
        {
            if (onboardDest[i] == bestIndex)
            {
                onboardDest.RemoveAt(i);
                dropped++;
            }
        }
        pax = Mathf.Max(0, pax - dropped);

        // Садим не всех сразу — берём случайное количество (минимум 1, максимум waiting)
        int available = best.waiting;
        int take = 0;
        if (available > 0 && pax < Capacity)
        {
            int maxTake = Mathf.Min(available, Capacity - pax);
            // Случайно берём от 1 до maxTake
            take = UnityEngine.Random.Range(1, maxTake + 1);
        }

        // Скрываем ровно столько людей, сколько сели
        for (int i = 0; i < best.people.Count; i++)
        {
            if (i < take) best.people[i].SetActive(false);
            // Остальные остаются видимыми (не все сели)
        }
        best.walkingToward = false;

        for (int i = 0; i < take; i++)
            onboardDest.Add(PickDestination(bestIndex));
        int earned = take * currentRoute.fare;
        if (take > 0)
        {
            money += earned;
            pax += take;
            totalPax += take;
        }

        Color green = new Color(0.72f, 0.94f, 0.66f);
        Color amber = new Color(1f, 0.78f, 0.4f);
        string leftBehind = (available - take) > 0 ? " · " + (available - take) + " остались" : "";
        if (dropped > 0 && take > 0)
            Toast("−" + dropped + " вышли · +" + take + " сели" + leftBehind + " · +" + Fmt(earned), green);
        else if (dropped > 0)
            Toast("−" + dropped + " вышли · новых пассажиров нет", amber);
        else if (take > 0)
            Toast("+" + Fmt(earned) + " · сели " + take + " чел." + leftBehind, green);
        else if (best.waiting > 0)
            Toast("Мест нет — едем дальше", amber);
        else
            Toast("Никто не вышел и не сел — едем дальше", amber);

        if (autoShot && !firstServeShot && take > 0) { firstServeShot = true; shotAt = runTime + 0.3f; }

        if (best == stops[stops.Count - 1])
        {
            winDelay = 1.2f;
            Toast("Конечная! Выпускаем пассажиров", new Color(1f, 0.85f, 0.5f));
        }
    }

    int PickDestination(int fromIndex)
    {
        int last = stops.Count - 1;
        if (fromIndex >= last) return last;
        // Ближние остановки выбираются чаще: пассажиры выходят по всему пути,
        // а не только на конечной.
        float r = Mathf.Pow(UnityEngine.Random.value, 1.35f);
        int dest = fromIndex + 1 + Mathf.FloorToInt(r * (last - fromIndex));
        return Mathf.Clamp(dest, fromIndex + 1, last);
    }

    void Win()
    {
        state = GameState.Win;
        resultShownAt = Time.time;
        speed = 0f;
        ShowResult(true);
        if (announcePanel) announcePanel.SetActive(false);
    }

    void Lose(string title, string sub)
    {
        if (state == GameState.Win || state == GameState.Lose) return;
        state = GameState.Lose;
        resultShownAt = Time.time;
        speed = 0f;
        ShowResult(false, title, sub);
        if (announcePanel) announcePanel.SetActive(false);
    }

    void Toast(string text, Color color)
    {
        if (!toastText) return;
        toastText.text = text;
        toastColor = color;
        toastText.color = color;
        toastLife = 2.2f;
    }

    void UpdateToast(float dt)
    {
        if (!toastText) return;
        if (toastLife > 0f) toastLife -= dt;
        float a = Mathf.Clamp01(toastLife * 1.6f);
        Color c = toastColor;
        c.a = a;
        toastText.color = c;
        var rt = toastText.rectTransform;
        rt.anchoredPosition = new Vector2(0f, -212f + (1f - Mathf.Clamp01(toastLife / 2.2f)) * 18f);
    }

    void UpdateShots(float dt)
    {
        if (!autoShot) return;
        runTime += dt;

        if (!menuShotDone && runTime > 0.9f)
        {
            menuShotDone = true;
            menuShotFrames = 0;
            Shot("01-menu.png");
        }
        if (!driveShot && runTime > 3.6f)
        {
            driveShot = true;
            Shot("02-drive.png");
        }
        if (shotAt > 0f && runTime >= shotAt)
        {
            shotAt = -1f;
            Shot("03-stop.png");
        }
        if (runTime > 12.5f)
        {
            Shot("04-late.png");
            Application.Quit();
        }
    }

    void Shot(string name)
    {
        if (string.IsNullOrEmpty(shotDir)) return;
        try
        {
            Directory.CreateDirectory(shotDir);
            ScreenCapture.CaptureScreenshot(Path.Combine(shotDir, name));
            shots++;
        }
        catch (Exception e) { Debug.LogWarning("shot failed: " + e.Message); }
    }

    void AutoUpdate(float dt)
    {
        if (menuShotFrames >= 0) menuShotFrames++;
        // Даём снять меню до автостарта: ждём несколько кадров после скриншота,
        // даже если загрузка первого кадра была долгой.
        if (state == GameState.Menu && menuShotDone && menuShotFrames > 10) StartGame();

        if (state == GameState.Playing)
        {
            Stop next = null;
            foreach (var s in stops) { if (!s.served) { next = s; break; } }

            autoGas = false;
            autoBrake = false;
            if (next != null)
            {
                float d = next.x - travelled;
                float target = 11.5f;
                if (d < 18f) target = 7.5f;
                if (d < 8f) target = 2.0f;
                foreach (var h in hazards)
                {
                    if (h.passed) continue;
                    float hd = h.x - travelled;
                    if (hd > 0f && hd < 16f) target = Mathf.Min(target, h.type == 0 ? 6.8f : 9.4f);
                }
                if (winDelay > 0f) target = 0f;

                autoGas = speed < target - 0.15f;
                autoBrake = speed > target + 0.25f;

                if (d < 1.35f && d > -1.35f && speed < 3.1f) TryServe();
            }
            else { autoBrake = true; }
        }
    }

    int SceneIndex(Stop s) { return stops.IndexOf(s); }

    public static string Fmt(float v)
    {
        int n = Mathf.RoundToInt(v);
        string sign = n < 0 ? "−" : "";
        string raw = Mathf.Abs(n).ToString();
        string outp = "";
        for (int i = 0; i < raw.Length; i++)
        {
            if (i > 0 && (raw.Length - i) % 3 == 0) outp += " ";
            outp += raw[i];
        }
        return sign + outp + " ₽";
    }
}
