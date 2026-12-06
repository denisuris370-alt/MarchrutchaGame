using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// Процедурный 3D-мир: дорога, город, маршрутка, остановки и снег.
// Никаких внешних ассетов — только примитивы Unity и материалы, созданные кодом.
public partial class MarshrutkaGame
{
    const float StopSideX = 5.2f;
    const float VanLaneX = 1.75f;
    const float ScenerySpan = 340f;
    const float SceneryOffset = -30f;

    // Расстояния между остановками увеличены, маршрут заметно длиннее.
    const float StopGapScale = 3.4f;
    const float RoadSpan = 340f;
    const float RoadOffsetZ = -30f;
    const float RoadTileLength = 8f;

    Vector3 camBasePos;
    Vector3 camLookTarget;
    Transform worldRoot;
    Transform[] roadTiles;
    Vector3[] roadTileBase;
    Transform[] wheels3D = new Transform[4];
    Transform[] snow3D = new Transform[90];
    Vector3[] snowVel = new Vector3[90];
    Transform[] laneMarks = new Transform[28];
    Vector3[] laneMarkBase = new Vector3[28];
    List<Transform> scenery = new List<Transform>();
    List<Vector3> sceneryBase = new List<Vector3>();
    Transform arrow3D;
    Renderer vanStripeL, vanStripeR;
    Material vanStripeMat;
    Renderer[] brakeLights = new Renderer[2];
    Material brakeMat;
    TextMesh vanNumberRear, vanNumberSideL, vanNumberSideR;
    Material standardMat;

    // Светофоры, знаки скорости 20 км/ч, пешеходные переходы
    class TrafficLight
    {
        public float x;           // позиция вдоль маршрута
        public GameObject go;
        public Material redMat, yellowMat, greenMat;
        public float phase;       // сдвиг фазы цикла
        public bool crossed;
    }

    class SpeedSign20
    {
        public float x;
        public GameObject go;
    }

    class Crosswalk
    {
        public float x;
        public GameObject go;
        // Пешеход на переходе
        public GameObject pedestrian;
        public bool pedActive;     // сейчас идёт?
        public float pedTimer;     // до следующего появления
        public float pedProgress;  // 0..1 — позиция пешехода через дорогу
        public int pedDir;         // 1 или -1
        public Transform pedRoot;
    }

    List<TrafficLight> trafficLights = new List<TrafficLight>();
    List<SpeedSign20> speedSigns20 = new List<SpeedSign20>();
    List<Crosswalk> crosswalks = new List<Crosswalk>();

    // Машины трафика
    class TrafficCar
    {
        public Transform root;
        public float lane;
        public float dist;
        public float speed;
        public bool parked;
        public float parkX;
        public float parkDist;
    }
    List<TrafficCar> trafficCars = new List<TrafficCar>();

    // Конечная площадка
    GameObject terminalGo;

    // Цикл светофора ~20 сек
    const float TLGreen  = 14f;
    const float TLYellow = 3f;
    const float TLRed    = 13f;
    const float TLCycle  = TLGreen + TLYellow + TLRed;

    // Возвращает 0=зелёный, 1=жёлтый, 2=красный
    int TLState(TrafficLight tl)
    {
        float t = Mathf.Repeat(time + tl.phase, TLCycle);
        if (t < TLGreen)  return 0;
        if (t < TLGreen + TLYellow) return 1;
        return 2;
    }

    static readonly Color SnowColor = new Color(0.78f, 0.84f, 0.92f);
    static readonly Color Asphalt = new Color(0.10f, 0.115f, 0.145f);
    static readonly Color Gold3D = new Color(1f, 0.78f, 0.32f);
    static readonly Color WindowGlow = new Color(1f, 0.78f, 0.38f);

    // Кривая дороги: плавные изгибы + умеренные повороты.
    // Амплитуды снижены — дорога реалистичнее городской улицы.
    static float RoadOffset(float dist)
    {
        // Мягкая базовая волна
        float smooth = Mathf.Sin(dist * 0.011f) * 6f
                     + Mathf.Sin(dist * 0.030f + 1.7f) * 2.2f
                     + Mathf.Sin(dist * 0.075f + 0.6f) * 0.9f;

        // Плавные повороты — широкая ступень, не резкая
        float turn = 0f;
        float t1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 85f)  / 28f))
                 - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 113f) / 28f));
        turn += t1 * 7f;

        float t2 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 195f) / 28f))
                 - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 223f) / 28f));
        turn -= t2 * 8f;

        float t3 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 335f) / 28f))
                 - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 363f) / 28f));
        turn += t3 * 7f;

        float t4 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 475f) / 28f))
                 - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 503f) / 28f));
        turn -= t4 * 7f;

        float t5 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 615f) / 28f))
                 - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dist - 643f) / 28f));
        turn += t5 * 8f;

        return smooth + turn;
    }

    static float RoadHeading(float dist)
    {
        const float d = 0.5f;
        float slope = (RoadOffset(dist + d) - RoadOffset(dist - d)) / (2f * d);
        return Mathf.Atan(slope) * Mathf.Rad2Deg;
    }

    // Смещение вбок от центра дороги с учётом поворота: правый край
    // дороги всегда остаётся правым, а остановки не уезжают с обочины.
    static Vector3 RoadSide(float dist, float side)
    {
        float h = RoadHeading(dist) * Mathf.Deg2Rad;
        return new Vector3(Mathf.Cos(h) * side, 0f, -Mathf.Sin(h) * side);
    }

    // ---------- материалы и примитивы ----------

    Material NewMat3D(Color c, float metallic = 0f, float smooth = 0.22f, bool emissive = false)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Unlit/Color");
        var m = new Material(sh);
        m.color = c;
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth);
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", c * 1.9f);
        }
        standardMat = m;
        return m;
    }

    Transform Node3D(string name, Transform parent, Vector3 pos)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        return go.transform;
    }

    GameObject Prim3D(PrimitiveType type, string name, Transform parent, Vector3 pos,
                      Vector3 scale, Color color, Vector3 euler, bool emissive = false,
                      float metallic = 0f, float smooth = 0.22f)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = NewMat3D(color, metallic, smooth, emissive);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        return go;
    }

    GameObject Cube3D(string name, Transform parent, Vector3 pos, Vector3 scale, Color color,
                      bool emissive = false, float metallic = 0f, float smooth = 0.22f)
    {
        return Prim3D(PrimitiveType.Cube, name, parent, pos, scale, color, Vector3.zero, emissive, metallic, smooth);
    }

    GameObject CubeRot3D(string name, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler,
                         Color color, bool emissive = false)
    {
        return Prim3D(PrimitiveType.Cube, name, parent, pos, scale, color, euler, emissive);
    }

    GameObject Cyl3D(string name, Transform parent, Vector3 pos, Vector3 scale, Color color,
                     Vector3 euler, bool emissive = false)
    {
        return Prim3D(PrimitiveType.Cylinder, name, parent, pos, scale, color, euler, emissive, 0f, 0.28f);
    }

    GameObject Sphere3D(string name, Transform parent, Vector3 pos, Vector3 scale, Color color,
                        bool emissive = false)
    {
        return Prim3D(PrimitiveType.Sphere, name, parent, pos, scale, color, Vector3.zero, emissive, 0f, 0.35f);
    }

    TextMesh Text3D(string name, Transform parent, Vector3 pos, Vector3 euler, string text,
                    int fontSize, float charSize, Color color)
    {
        var go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
        var tm = go.AddComponent<TextMesh>();
        tm.font = GetFont();
        tm.text = text;
        tm.fontSize = fontSize;
        tm.characterSize = charSize;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = color;
        tm.richText = false;
        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null && tm.font != null) mr.sharedMaterial = tm.font.material;
        return tm;
    }

    // ---------- камера, свет, сцена ----------

    void BuildArt()
    {
        // Вся графика теперь трёхмерная и строится в BuildScene().
        // HUD по-прежнему использует процедурные спрайты из GameArt.
    }

    void BuildCamera()
    {
        var go = new GameObject("Main Camera");
        go.tag = "MainCamera";
        var cam = go.AddComponent<Camera>();
        cam.orthographic = false;
        cam.fieldOfView = 54f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 320f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.045f, 0.065f, 0.115f);

        camBasePos = new Vector3(VanLaneX, 4.25f, -8.6f);
        camLookTarget = new Vector3(VanLaneX, 0.9f, 7.5f);
        go.transform.position = camBasePos;
        go.transform.LookAt(camLookTarget);
        camTr = go.transform;

        var sunGo = new GameObject("Winter Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.94f, 0.84f);
        sun.intensity = 0.92f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.72f;
        sunGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);

        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.34f, 0.39f, 0.50f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.0062f;
        RenderSettings.fogColor = new Color(0.08f, 0.11f, 0.18f);
    }

    void BuildScene()
    {
        worldRoot = Node3D("World3D", null, Vector3.zero);
        BuildGround();
        BuildScenery();
        BuildSkyline();
        BuildClouds();
        BuildRouteStops();
        BuildTerminalSquare();
        BuildHazards();
        BuildTrafficLights();
        BuildSpeedSigns20();
        BuildCrosswalks();
        BuildTrafficCars();
        BuildGasStations();
        BuildVan();
        BuildSnow();
        BuildArrow();
    }

    void BuildGround()
    {
        Cube3D("SnowField", worldRoot, new Vector3(0f, -0.18f, 80f), new Vector3(140f, 0.3f, 240f), SnowColor);

        // Дорога собрана из коротких плит. Каждая плита смещается и
        // поворачивается по кривой маршрута — так получаются повороты.
        int tileCount = Mathf.CeilToInt(RoadSpan / RoadTileLength);
        roadTiles = new Transform[tileCount];
        roadTileBase = new Vector3[tileCount];
        for (int i = 0; i < tileCount; i++)
        {
            float z = i * RoadTileLength + RoadOffsetZ;
            var root = Node3D("RoadTile" + i, worldRoot, new Vector3(0f, 0f, z));
            float len = RoadTileLength + 0.35f;
            // Асфальт — ровно на y=0
            Cube3D("Road", root, new Vector3(0f, -0.06f, 0f), new Vector3(7.6f, 0.12f, len), Asphalt, false, 0f, 0.35f);
            // Снежные обочины — чуть ниже дороги
            Cube3D("ShoulderL", root, new Vector3(-5.4f, -0.03f, 0f), new Vector3(3.4f, 0.10f, len), SnowColor);
            Cube3D("ShoulderR", root, new Vector3( 5.4f, -0.03f, 0f), new Vector3(3.4f, 0.10f, len), SnowColor);
            // Белые краевые полосы
            Cube3D("EdgeLineL", root, new Vector3(-3.68f, 0.01f, 0f), new Vector3(0.12f, 0.02f, len), new Color(0.92f, 0.90f, 0.84f));
            Cube3D("EdgeLineR", root, new Vector3( 3.68f, 0.01f, 0f), new Vector3(0.12f, 0.02f, len), new Color(0.92f, 0.90f, 0.84f));
            // Бордюры — чётко над дорогой
            Color curbCol = new Color(0.74f, 0.74f, 0.70f);
            Cube3D("CurbL", root, new Vector3(-3.84f, 0.08f, 0f), new Vector3(0.20f, 0.16f, len), curbCol);
            Cube3D("CurbR", root, new Vector3( 3.84f, 0.08f, 0f), new Vector3(0.20f, 0.16f, len), curbCol);
            // Тротуары — на одном уровне с верхом бордюра
            Color swCol = new Color(0.50f, 0.52f, 0.54f);
            Cube3D("SidewalkL", root, new Vector3(-5.4f, 0.09f, 0f), new Vector3(2.8f, 0.07f, len), swCol);
            Cube3D("SidewalkR", root, new Vector3( 5.4f, 0.09f, 0f), new Vector3(2.8f, 0.07f, len), swCol);
            // Снег на тротуарах — тонкий слой
            Cube3D("SwSnowL", root, new Vector3(-5.4f, 0.14f, 0f), new Vector3(2.6f, 0.03f, len), new Color(0.84f, 0.88f, 0.94f));
            Cube3D("SwSnowR", root, new Vector3( 5.4f, 0.14f, 0f), new Vector3(2.6f, 0.03f, len), new Color(0.84f, 0.88f, 0.94f));
            roadTiles[i] = root;
            roadTileBase[i] = new Vector3(0f, 0f, z);
        }

        for (int i = 0; i < laneMarks.Length; i++)
        {
            float z = i * 8f;
            var mark = Cube3D("LaneMark" + i, worldRoot, new Vector3(0f, 0.018f, z),
                new Vector3(0.16f, 0.025f, 2.5f), new Color(0.92f, 0.88f, 0.68f), true);
            laneMarks[i] = mark.transform;
            laneMarkBase[i] = new Vector3(0f, 0.018f, z);
        }
    }

    void AddScenery(Transform tr)
    {
        scenery.Add(tr);
        sceneryBase.Add(tr.localPosition);
    }

    void BuildScenery()
    {
        // Дома вдоль дороги.
        for (int i = 0; i < 20; i++)
        {
            int side = (i % 2 == 0) ? -1 : 1;
            float x = side * Random.Range(10.5f, 17.5f);
            float z = i * 12f + Random.Range(-3f, 3f);
            float w = Random.Range(4.5f, 8.5f);
            float h = Random.Range(5f, 15f);
            float d = Random.Range(5f, 9f);
            float tone = Random.Range(0.20f, 0.38f);
            Color body = new Color(tone * 1.05f, tone, tone * 0.92f);

            var root = Node3D("Building" + i, worldRoot, new Vector3(x, 0f, z));
            Cube3D("Body", root, new Vector3(0f, h * 0.5f, 0f), new Vector3(w, h, d), body);
            Cube3D("RoofSnow", root, new Vector3(0f, h + 0.09f, 0f), new Vector3(w + 0.2f, 0.18f, d + 0.2f), SnowColor);

            if (i % 2 == 0)
            {
                for (int fy = 1; fy * 2.4f < h - 1.2f; fy++)
                {
                    for (int fz = -1; fz <= 1; fz += 2)
                    {
                        Cube3D("Window", root,
                            new Vector3(-side * (w * 0.5f + 0.025f), fy * 2.4f, fz * d * 0.22f),
                            new Vector3(0.06f, 0.7f, 1.0f), WindowGlow, true);
                    }
                }
            }
            AddScenery(root);
        }

        // Деревья — зимние, без листьев. Крона = тонкие серо-коричневые ветки,
        // снег лежит аккуратными слоями как на ёлке.
        for (int i = 0; i < 28; i++)
        {
            int side = (i % 2 == 0) ? -1 : 1;
            float x = side * Random.Range(6.4f, 11.5f);
            float z = i * 9f + Random.Range(-2f, 2f);
            float s = Random.Range(0.75f, 1.35f);

            var root = Node3D("Tree" + i, worldRoot, new Vector3(x, 0f, z));

            // Ствол
            Color bark = new Color(0.22f, 0.16f, 0.10f);
            Cyl3D("Trunk", root, new Vector3(0f, 0.9f * s, 0f),
                new Vector3(0.15f * s, 0.9f * s, 0.15f * s), bark, Vector3.zero);

            // Голые ветки — несколько тонких цилиндров расходятся от ствола
            Color branch = new Color(0.24f, 0.17f, 0.10f);
            float bh = 1.6f * s;
            // Вертикальный центр
            Cyl3D("BranchC", root, new Vector3(0f, bh + 0.5f * s, 0f),
                new Vector3(0.07f * s, 0.5f * s, 0.07f * s), branch, Vector3.zero);
            // Четыре боковые ветки по сторонам
            float[] bx4 = { -0.5f, 0.5f, 0f, 0f };
            float[] bz4 = { 0f, 0f, -0.5f, 0.5f };
            for (int b = 0; b < 4; b++)
            {
                Cyl3D("Branch" + b, root,
                    new Vector3(bx4[b] * s * 0.5f, bh, bz4[b] * s * 0.5f),
                    new Vector3(0.055f * s, 0.42f * s, 0.055f * s),
                    branch, new Vector3(0f, b * 90f, 32f));
            }

            // Снег — три уплощённых шара пирамидой сверху вниз
            Sphere3D("Snow0", root, new Vector3(0f, bh + 0.90f * s, 0f),
                new Vector3(0.52f * s, 0.14f * s, 0.52f * s), SnowColor);
            Sphere3D("Snow1", root, new Vector3(0f, bh + 0.52f * s, 0f),
                new Vector3(0.80f * s, 0.13f * s, 0.80f * s), SnowColor);
            Sphere3D("Snow2", root, new Vector3(0f, bh + 0.18f * s, 0f),
                new Vector3(1.05f * s, 0.11f * s, 1.05f * s), SnowColor);

            AddScenery(root);
        }

        // Фонари.
        for (int i = 0; i < 14; i++)
        {
            int side = (i % 2 == 0) ? -1 : 1;
            float x = side * 4.95f;
            float z = i * 17f + 5f;
            var root = Node3D("Lamp" + i, worldRoot, new Vector3(x, 0f, z));
            Cyl3D("Pole", root, new Vector3(0f, 1.7f, 0f), new Vector3(0.09f, 1.7f, 0.09f),
                new Color(0.16f, 0.17f, 0.20f), Vector3.zero);
            Cube3D("Arm", root, new Vector3(-side * 0.45f, 3.35f, 0f),
                new Vector3(0.95f, 0.08f, 0.08f), new Color(0.16f, 0.17f, 0.20f));
            Sphere3D("Lamp", root, new Vector3(-side * 0.9f, 3.25f, 0f),
                new Vector3(0.24f, 0.16f, 0.24f), new Color(1f, 0.76f, 0.36f), true);
            AddScenery(root);
        }

        // Сугробы.
        for (int i = 0; i < 18; i++)
        {
            int side = (i % 2 == 0) ? -1 : 1;
            float x = side * Random.Range(4.4f, 5.6f);
            float z = i * 13f + Random.Range(-3f, 3f);
            var root = Node3D("SnowBank" + i, worldRoot, new Vector3(x, 0.05f, z));
            Sphere3D("Mound", root, Vector3.zero,
                new Vector3(Random.Range(1.4f, 2.4f), Random.Range(0.30f, 0.55f), Random.Range(1.8f, 3.2f)),
                SnowColor);
            AddScenery(root);
        }

        // Пешеходы на тротуарах.
        for (int i = 0; i < 12; i++)
        {
            int side = (i % 2 == 0) ? -1 : 1;
            float x = side * 5.0f;
            float z = i * 22f + Random.Range(-4f, 4f);
            var root = Node3D("SidewalkPed" + i, worldRoot, new Vector3(x, 0f, z));
            int seed = 100 + i;
            Color[] coats2 = {
                new Color(0.60f, 0.18f, 0.18f), new Color(0.16f, 0.26f, 0.50f),
                new Color(0.18f, 0.36f, 0.24f), new Color(0.40f, 0.22f, 0.44f),
                new Color(0.50f, 0.32f, 0.14f), new Color(0.20f, 0.20f, 0.24f)
            };
            Color coat2 = coats2[seed % coats2.Length];
            Cyl3D("Legs", root, new Vector3(0f, 0.40f, 0f), new Vector3(0.26f, 0.40f, 0.26f),
                new Color(0.10f, 0.11f, 0.14f), Vector3.zero);
            Sphere3D("Coat", root, new Vector3(0f, 1.00f, 0f), new Vector3(0.50f, 0.65f, 0.42f), coat2);
            Sphere3D("Head", root, new Vector3(0f, 1.52f, 0f), new Vector3(0.27f, 0.30f, 0.27f),
                new Color(0.78f, 0.62f, 0.48f));
            Cube3D("Hat", root, new Vector3(0f, 1.70f, 0f), new Vector3(0.29f, 0.10f, 0.29f),
                new Color(0.12f, 0.14f, 0.18f));
            AddScenery(root);
        }
    }

    void BuildSkyline()
    {
        for (int i = 0; i < 22; i++)
        {
            float x = -55f + i * 5.2f;
            float h = Random.Range(5f, 19f);
            float d = Random.Range(3f, 7f);
            Cube3D("Skyline", worldRoot, new Vector3(x, h * 0.5f, 190f + Random.Range(-6f, 6f)),
                new Vector3(Random.Range(3.2f, 5.2f), h, d), new Color(0.12f, 0.14f, 0.19f));
        }
        Sphere3D("Moon", null, new Vector3(-32f, 27f, 120f), new Vector3(7f, 7f, 7f),
            new Color(0.86f, 0.89f, 0.82f), true);
    }

    void BuildClouds()
    {
        for (int i = 0; i < 6; i++)
        {
            var root = Node3D("Cloud" + i, null,
                new Vector3(Random.Range(-38f, 38f), Random.Range(17f, 25f), Random.Range(55f, 150f)));
            for (int k = 0; k < 3; k++)
            {
                Sphere3D("Puff", root,
                    new Vector3(k * 2.6f - 2.6f, Random.Range(-0.4f, 0.4f), Random.Range(-0.8f, 0.8f)),
                    new Vector3(Random.Range(4f, 7f), Random.Range(1.2f, 2f), Random.Range(2.5f, 4.5f)),
                    new Color(0.78f, 0.82f, 0.90f));
            }
            clouds.Add(new CloudRef
            {
                tr = root,
                speed = Random.Range(0.12f, 0.35f),
                baseY = root.position.y,
                phase = Random.Range(0f, 10f)
            });
        }
    }

    // ---------- остановки ----------

    void BuildRouteStops()
    {
        string[] names = currentRoute.stops;
        float[] gaps = currentRoute.gaps;
        float x = 26f;

        for (int i = 0; i < names.Length; i++)
        {
            x += gaps[i] * StopGapScale;
            var s = new Stop { name = names[i], x = x };
            s.baseWaiting = (currentRoute.waiting != null && i < currentRoute.waiting.Length)
                ? currentRoute.waiting[i]
                : (i == names.Length - 1 ? 1 : (Random.value < 0.45f ? 3 : 2));
            s.waiting = s.baseWaiting;

            var root = Node3D("Stop_" + names[i], worldRoot, new Vector3(StopSideX, 0f, 0f));
            s.root = root.gameObject;
            BuildShelter(root, names[i]);

            for (int p = 0; p < s.baseWaiting; p++)
            {
                var person = BuildPerson(root, new Vector3(-0.12f - p * 0.24f, 0f, -0.55f + p * 0.55f), i + p);
                s.people.Add(person);
            }
            stops.Add(s);
        }
    }

    void BuildShelter(Transform root, string stopName)
    {
        Color frame = new Color(0.16f, 0.24f, 0.34f);
        Color glass = new Color(0.20f, 0.34f, 0.46f);

        Cube3D("ShelterBack", root, new Vector3(0.68f, 1.25f, 0f),
            new Vector3(0.10f, 2.3f, 2.05f), glass);
        Cube3D("Roof", root, new Vector3(0f, 2.46f, 0f),
            new Vector3(1.55f, 0.13f, 2.30f), SnowColor);
        Cube3D("RoofTrim", root, new Vector3(0f, 2.38f, 0f),
            new Vector3(1.52f, 0.06f, 2.26f), frame);
        for (int p = 0; p < 4; p++)
        {
            float px = (p % 2 == 0) ? -0.62f : 0.62f;
            float pz = (p < 2) ? -0.92f : 0.92f;
            Cube3D("Post", root, new Vector3(px, 1.18f, pz),
                new Vector3(0.09f, 2.36f, 0.09f), frame);
        }
        Cube3D("Bench", root, new Vector3(0.30f, 0.55f, 0f),
            new Vector3(0.48f, 0.10f, 1.55f), new Color(0.28f, 0.18f, 0.11f));

        // Табличка с названием остановки — аккуратная, текст не вылезает.
        Cube3D("StopBoard", root, new Vector3(-0.82f, 2.85f, 0f),
            new Vector3(0.07f, 0.68f, 2.05f), new Color(0.08f, 0.18f, 0.30f));
        Text3D("StopName", root, new Vector3(-0.87f, 2.85f, 0f), new Vector3(0f, 90f, 0f),
            ShortStopName(stopName), 42, 0.076f, new Color(1f, 0.90f, 0.66f));

        // Столб с дорожным знаком.
        Cyl3D("SignPole", root, new Vector3(-1.02f, 1.35f, 1.05f),
            new Vector3(0.07f, 1.35f, 0.07f), frame, Vector3.zero);
        Cube3D("SignPlate", root, new Vector3(-1.02f, 2.55f, 1.05f),
            new Vector3(0.07f, 0.62f, 0.62f), new Color(0.72f, 0.16f, 0.15f));
        Cube3D("SignStripe", root, new Vector3(-1.06f, 2.55f, 1.05f),
            new Vector3(0.03f, 0.16f, 0.46f), new Color(0.95f, 0.93f, 0.86f));
    }

    string ShortStopName(string name)
    {
        if (name.Length <= 16) return name;
        return name.Substring(0, 14) + "…";
    }

    GameObject BuildPerson(Transform parent, Vector3 pos, int seed)
    {
        Color[] coats = {
            new Color(0.66f, 0.18f, 0.20f), new Color(0.16f, 0.28f, 0.48f),
            new Color(0.18f, 0.38f, 0.26f), new Color(0.42f, 0.24f, 0.46f),
            new Color(0.52f, 0.34f, 0.16f), new Color(0.22f, 0.22f, 0.25f)
        };
        Color coat = coats[Mathf.Abs(seed) % coats.Length];
        var root = Node3D("Person" + seed, parent, pos);
        Cyl3D("Legs", root, new Vector3(0f, 0.40f, 0f), new Vector3(0.28f, 0.40f, 0.28f),
            new Color(0.10f, 0.11f, 0.14f), Vector3.zero);
        Sphere3D("Coat", root, new Vector3(0f, 1.02f, 0f), new Vector3(0.54f, 0.68f, 0.44f), coat);
        Sphere3D("Head", root, new Vector3(0f, 1.55f, 0f), new Vector3(0.29f, 0.32f, 0.29f),
            new Color(0.78f, 0.62f, 0.48f));
        Cube3D("Hat", root, new Vector3(0f, 1.73f, 0f), new Vector3(0.31f, 0.11f, 0.31f),
            new Color(0.12f, 0.14f, 0.18f));
        return root.gameObject;
    }

    // ---------- препятствия ----------

    void BuildHazards()
    {
        for (int i = 0; i < stops.Count - 1; i++)
        {
            float a = stops[i].x;
            float b = stops[i + 1].x;

            var bumpRoot = Node3D("SpeedBump", null, Vector3.zero);
            Cube3D("BumpBase", bumpRoot, new Vector3(0f, 0.06f, 0f),
                new Vector3(6.9f, 0.12f, 0.72f), new Color(0.85f, 0.64f, 0.12f));
            for (int k = -3; k <= 3; k++)
            {
                Cube3D("BumpStripe", bumpRoot, new Vector3(k * 0.95f, 0.075f, 0f),
                    new Vector3(0.38f, 0.13f, 0.74f), new Color(0.06f, 0.06f, 0.07f));
            }
            hazards.Add(new Hazard { x = a + (b - a) * 0.56f, type = 0, go = bumpRoot.gameObject });

            if (i % 2 == 1)
            {
                var camRoot = Node3D("GIBDD", null, Vector3.zero);
                Cyl3D("Pole", camRoot, new Vector3(4.55f, 1.35f, 0f),
                    new Vector3(0.09f, 1.35f, 0.09f), new Color(0.18f, 0.19f, 0.23f), Vector3.zero);
                Cube3D("CameraBody", camRoot, new Vector3(4.55f, 2.78f, 0f),
                    new Vector3(0.38f, 0.26f, 0.58f), new Color(0.12f, 0.13f, 0.16f));
                Cube3D("CameraLens", camRoot, new Vector3(4.34f, 2.78f, 0f),
                    new Vector3(0.05f, 0.15f, 0.15f), new Color(0.3f, 0.55f, 0.8f), true);
                hazards.Add(new Hazard { x = a + (b - a) * 0.30f, type = 1, go = camRoot.gameObject });
            }
        }
    }

    // ---------- маршрутка ----------

    void BuildVan()
    {
        var root = Node3D("Marshrutka", null, new Vector3(VanLaneX, 0f, 0f));
        vanRoot = root;

        Color white = new Color(0.90f, 0.90f, 0.86f);
        Color dark = new Color(0.10f, 0.12f, 0.16f);
        Color glass = new Color(0.07f, 0.13f, 0.20f);
        Color bumper = new Color(0.22f, 0.24f, 0.28f);

        Cube3D("Body", root, new Vector3(0f, 1.02f, 0f), new Vector3(1.90f, 1.28f, 4.20f), white);
        Cube3D("Skirt", root, new Vector3(0f, 0.47f, 0f), new Vector3(2.00f, 0.42f, 4.28f), bumper);
        Cube3D("Roof", root, new Vector3(0f, 1.70f, 0f), new Vector3(1.82f, 0.18f, 3.95f), white);
        Cube3D("RoofSnow", root, new Vector3(0f, 1.81f, 0f), new Vector3(1.72f, 0.06f, 3.72f), SnowColor);
        Cube3D("BumperFront", root, new Vector3(0f, 0.55f, 2.16f), new Vector3(1.94f, 0.26f, 0.12f), bumper);
        Cube3D("BumperRear", root, new Vector3(0f, 0.55f, -2.16f), new Vector3(1.94f, 0.26f, 0.12f), bumper);

        // Стёкла.
        Cube3D("Windshield", root, new Vector3(0f, 1.32f, 2.115f), new Vector3(1.62f, 0.50f, 0.05f), glass);
        Cube3D("RearWindow", root, new Vector3(0f, 1.34f, -2.115f), new Vector3(1.44f, 0.52f, 0.05f), glass);
        for (int side = -1; side <= 1; side += 2)
        {
            Cube3D("SideWindowA", root, new Vector3(side * 0.965f, 1.34f, 0.72f),
                new Vector3(0.05f, 0.52f, 1.42f), glass);
            Cube3D("SideWindowB", root, new Vector3(side * 0.965f, 1.34f, -1.05f),
                new Vector3(0.05f, 0.52f, 1.26f), glass);
        }

        // Полоса цвета маршрута.
        vanStripeMat = NewMat3D(currentRoute.color, 0f, 0.35f);
        vanStripeL = Cube3D("StripeL", root, new Vector3(-0.963f, 0.83f, 0f),
            new Vector3(0.05f, 0.26f, 3.65f), currentRoute.color).GetComponent<Renderer>();
        vanStripeR = Cube3D("StripeR", root, new Vector3(0.963f, 0.83f, 0f),
            new Vector3(0.05f, 0.26f, 3.65f), currentRoute.color).GetComponent<Renderer>();
        vanStripeL.sharedMaterial = vanStripeMat;
        vanStripeR.sharedMaterial = vanStripeMat;
        var rearStripe = Cube3D("StripeRear", root, new Vector3(0f, 0.83f, -2.13f),
            new Vector3(1.78f, 0.22f, 0.05f), currentRoute.color).GetComponent<Renderer>();
        rearStripe.sharedMaterial = vanStripeMat;

        // Колёса.
        float[] wx = { -0.88f, 0.88f, -0.88f, 0.88f };
        float[] wz = { -1.34f, -1.34f, 1.34f, 1.34f };
        for (int i = 0; i < 4; i++)
        {
            var pivot = Node3D("WheelPivot" + i, root, new Vector3(wx[i], 0.46f, wz[i]));
            Cyl3D("Tyre", pivot, Vector3.zero, new Vector3(0.92f, 0.16f, 0.92f),
                new Color(0.045f, 0.045f, 0.05f), new Vector3(0f, 0f, 90f));
            Cyl3D("Hub", pivot, new Vector3(wx[i] > 0f ? 0.09f : -0.09f, 0f, 0f),
                new Vector3(0.46f, 0.17f, 0.46f), new Color(0.55f, 0.57f, 0.60f), new Vector3(0f, 0f, 90f));
            wheels3D[i] = pivot;
        }

        // Фары и стоп-сигналы.
        Sphere3D("HeadlightL", root, new Vector3(-0.62f, 0.80f, 2.18f),
            new Vector3(0.22f, 0.16f, 0.12f), new Color(1f, 0.88f, 0.58f), true);
        Sphere3D("HeadlightR", root, new Vector3(0.62f, 0.80f, 2.18f),
            new Vector3(0.22f, 0.16f, 0.12f), new Color(1f, 0.88f, 0.58f), true);

        brakeMat = NewMat3D(new Color(0.35f, 0.04f, 0.04f), 0f, 0.4f, false);
        for (int i = 0; i < 2; i++)
        {
            float bx = i == 0 ? -0.66f : 0.66f;
            var bl = Cube3D("BrakeLight" + i, root, new Vector3(bx, 0.86f, -2.18f),
                new Vector3(0.26f, 0.15f, 0.05f), new Color(0.35f, 0.04f, 0.04f));
            bl.GetComponent<Renderer>().sharedMaterial = brakeMat;
            brakeLights[i] = bl.GetComponent<Renderer>();
        }

        var spotGo = new GameObject("HeadlightBeam");
        spotGo.transform.SetParent(root, false);
        spotGo.transform.localPosition = new Vector3(0f, 0.9f, 2.3f);
        spotGo.transform.localRotation = Quaternion.Euler(7f, 0f, 0f);
        var spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.88f, 0.64f);
        spot.intensity = 2.2f;
        spot.range = 34f;
        spot.spotAngle = 58f;
        spot.shadows = LightShadows.None;

        // Номер маршрута — маленький аккуратный щиток у передней двери.
        // Белый фон щитка спереди
        Cube3D("NumBoardFront", root, new Vector3(0f, 1.55f, 2.12f),
            new Vector3(0.52f, 0.26f, 0.04f), new Color(0.92f, 0.92f, 0.88f));
        vanNumberRear = Text3D("RouteNumberFront", root, new Vector3(0f, 1.55f, 2.145f),
            new Vector3(0f, 0f, 0f), currentRoute.number, 48, 0.082f,
            new Color(0.08f, 0.08f, 0.10f));

        // Боковые щитки — маленькие, у передней двери
        Cube3D("NumBoardL", root, new Vector3(-0.97f, 1.52f, 1.55f),
            new Vector3(0.04f, 0.22f, 0.42f), new Color(0.92f, 0.92f, 0.88f));
        vanNumberSideL = Text3D("RouteNumberL", root, new Vector3(-0.985f, 1.52f, 1.55f),
            new Vector3(0f, 90f, 0f), currentRoute.number, 48, 0.068f,
            new Color(0.08f, 0.08f, 0.10f));

        Cube3D("NumBoardR", root, new Vector3(0.97f, 1.52f, 1.55f),
            new Vector3(0.04f, 0.22f, 0.42f), new Color(0.92f, 0.92f, 0.88f));
        vanNumberSideR = Text3D("RouteNumberR", root, new Vector3(0.985f, 1.52f, 1.55f),
            new Vector3(0f, -90f, 0f), currentRoute.number, 48, 0.068f,
            new Color(0.08f, 0.08f, 0.10f));

        // Зеркала.
        for (int side = -1; side <= 1; side += 2)
        {
            Cube3D("Mirror", root, new Vector3(side * 1.04f, 1.48f, 1.82f),
                new Vector3(0.14f, 0.22f, 0.08f), dark);
        }
    }

    void BuildSnow()
    {
        for (int i = 0; i < snow3D.Length; i++)
        {
            var flake = Sphere3D("Snow" + i, null,
                new Vector3(Random.Range(-13f, 13f), Random.Range(0.5f, 9f), Random.Range(-9f, 48f)),
                Vector3.one * Random.Range(0.035f, 0.085f), new Color(0.92f, 0.96f, 1f), true);
            snow3D[i] = flake.transform;
            snowVel[i] = new Vector3(Random.Range(-0.25f, 0.25f), -Random.Range(0.6f, 1.4f), Random.Range(-0.2f, 0.2f));
        }
    }

    void BuildArrow()
    {
        var root = Node3D("NextStopArrow", null, new Vector3(StopSideX, 3.8f, 0f));
        Cube3D("ArrowShaft", root, new Vector3(0f, 0.35f, 0f), new Vector3(0.10f, 0.52f, 0.10f), Gold3D, true);
        CubeRot3D("ArrowL", root, new Vector3(-0.17f, 0.02f, 0f), new Vector3(0.10f, 0.34f, 0.10f),
            new Vector3(0f, 0f, 42f), Gold3D, true);
        CubeRot3D("ArrowR", root, new Vector3(0.17f, 0.02f, 0f), new Vector3(0.10f, 0.34f, 0.10f),
            new Vector3(0f, 0f, -42f), Gold3D, true);
        arrow3D = root;
    }

    // ---------- перестроение маршрута ----------

    void RebuildRoute()
    {
        foreach (var s in stops) if (s.root) Destroy(s.root);
        foreach (var h in hazards) if (h.go) Destroy(h.go);
        foreach (var tl in trafficLights) if (tl.go) Destroy(tl.go);
        foreach (var sg in speedSigns20) if (sg.go) Destroy(sg.go);
        foreach (var cw in crosswalks) if (cw.go) Destroy(cw.go);
        foreach (var tc in trafficCars) if (tc.root) Destroy(tc.root.gameObject);
        foreach (var gs in gasStations) if (gs.go) Destroy(gs.go);
        if (terminalGo) Destroy(terminalGo);
        stops.Clear();
        hazards.Clear();
        trafficLights.Clear();
        speedSigns20.Clear();
        crosswalks.Clear();
        trafficCars.Clear();
        gasStations.Clear();
        if (arrow3D) Destroy(arrow3D.gameObject);

        if (vanStripeMat) vanStripeMat.color = currentRoute.color;
        if (vanNumberRear) vanNumberRear.text = currentRoute.number;
        if (vanNumberSideL) vanNumberSideL.text = currentRoute.number;
        if (vanNumberSideR) vanNumberSideR.text = currentRoute.number;

        BuildRouteStops();
        BuildTerminalSquare();
        BuildHazards();
        BuildTrafficLights();
        BuildSpeedSigns20();
        BuildCrosswalks();
        BuildTrafficCars();
        BuildGasStations();
        BuildArrow();
        UpdateAllObjects();
    }

    // ---------- анимация ----------

    void UpdateAmbient(float dt)
    {
        float baseX = VanLaneX + RoadOffset(travelled);
        for (int i = 0; i < snow3D.Length; i++)
        {
            if (!snow3D[i]) continue;
            var p = snow3D[i].position;
            p += snowVel[i] * dt;
            p.z -= speed * 0.92f * dt;
            if (p.y < 0.18f || p.z < -12f)
            {
                p = new Vector3(baseX + Random.Range(-13f, 13f), Random.Range(4f, 9f), Random.Range(-9f, 48f));
            }
            if (p.x < baseX - 14f) p.x = baseX + 14f;
            if (p.x > baseX + 14f) p.x = baseX - 14f;
            snow3D[i].position = p;
        }

        foreach (var c in clouds)
        {
            var p = c.tr.position;
            p.x += c.speed * dt;
            if (p.x > 42f) p.x = -42f;
            p.y = c.baseY + Mathf.Sin(time * 0.22f + c.phase) * 0.25f;
            c.tr.position = p;
        }

        float spin = -speed * dt / 0.46f * Mathf.Rad2Deg;
        for (int i = 0; i < wheels3D.Length; i++)
            if (wheels3D[i]) wheels3D[i].Rotate(Vector3.right, spin, Space.Self);

        bool braking = state == GameState.Playing && speed > 0.05f &&
            (autoPilot ? autoBrake : (Input.GetKey(KeyCode.DownArrow) || Input.GetKey(KeyCode.S)));
        if (brakeMat)
        {
            Color off = new Color(0.35f, 0.04f, 0.04f);
            Color on = new Color(1f, 0.12f, 0.06f);
            brakeMat.color = braking ? on : off;
            if (brakeMat.HasProperty("_EmissionColor"))
            {
                if (braking) brakeMat.EnableKeyword("_EMISSION");
                brakeMat.SetColor("_EmissionColor", braking ? on * 2.2f : Color.black);
            }
        }
    }

    void UpdateObjectsPositions()
    {
        float vanX = VanLaneX + RoadOffset(travelled);
        float vanHeading = RoadHeading(travelled);
        Quaternion vanYaw = Quaternion.Euler(0f, vanHeading, 0f);

        if (vanRoot)
        {
            float bob = Mathf.Sin(time * 9f) * 0.018f * (speed / MaxSpeed);
            vanRoot.localPosition = new Vector3(vanX, bob, 0f);
            vanRoot.localRotation = vanYaw;
        }

        // Камера едет за маршруткой и поворачивает вместе с дорогой.
        Vector3 vanPos = new Vector3(vanX, 0f, 0f);
        camBasePos = vanPos + vanYaw * new Vector3(0f, 4.25f, -8.6f);
        camLookTarget = vanPos + vanYaw * new Vector3(0f, 0.9f, 7.5f);

        for (int i = 0; i < roadTiles.Length; i++)
        {
            if (!roadTiles[i]) continue;
            var b = roadTileBase[i];
            float z = Mathf.Repeat(b.z - travelled, RoadSpan) + RoadOffsetZ;
            float dist = z + travelled;
            roadTiles[i].position = new Vector3(RoadOffset(dist), 0f, z);
            roadTiles[i].rotation = Quaternion.Euler(0f, RoadHeading(dist), 0f);
        }

        for (int i = 0; i < scenery.Count; i++)
        {
            if (!scenery[i]) continue;
            var p = sceneryBase[i];
            p.z = Mathf.Repeat(p.z - travelled, ScenerySpan) + SceneryOffset;
            float dist = p.z + travelled;
            p.x += RoadOffset(dist);
            scenery[i].position = p;
            scenery[i].rotation = Quaternion.Euler(0f, RoadHeading(dist), 0f);
        }
        for (int i = 0; i < laneMarks.Length; i++)
        {
            if (!laneMarks[i]) continue;
            var p = laneMarkBase[i];
            p.z = Mathf.Repeat(p.z - travelled, ScenerySpan) + SceneryOffset;
            float dist = p.z + travelled;
            p.x += RoadOffset(dist);
            laneMarks[i].position = p;
            laneMarks[i].rotation = Quaternion.Euler(0f, RoadHeading(dist), 0f);
        }

        foreach (var s in stops)
        {
            if (!s.root) continue;
            float sz = s.x - travelled;
            Vector3 side = RoadSide(s.x, StopSideX);
            s.root.transform.position = new Vector3(RoadOffset(s.x) + side.x, 0f, sz + side.z);
            s.root.transform.rotation = Quaternion.Euler(0f, RoadHeading(s.x), 0f);
            s.root.SetActive(sz > -18f && sz < 185f);
        }

        foreach (var h in hazards)
        {
            if (!h.go) continue;
            float hz = h.x - travelled;
            h.go.transform.position = new Vector3(RoadOffset(h.x), 0f, hz);
            h.go.transform.rotation = Quaternion.Euler(0f, RoadHeading(h.x), 0f);
            h.go.SetActive(hz > -18f && hz < 185f);
        }

        Stop next = null;
        foreach (var s in stops) { if (!s.served) { next = s; break; } }
        if (arrow3D)
        {
            if (next != null && state != GameState.Menu)
            {
                float az = next.x - travelled;
                Vector3 side = RoadSide(next.x, StopSideX);
                arrow3D.position = new Vector3(RoadOffset(next.x) + side.x,
                    3.75f + Mathf.Sin(time * 4f) * 0.08f, az + side.z);
                arrow3D.rotation = Quaternion.Euler(0f, RoadHeading(next.x), 0f);
                arrow3D.gameObject.SetActive(az > -5f && az < 65f);
            }
            else arrow3D.gameObject.SetActive(false);
        }
    }

    // ─── Светофоры ───────────────────────────────────────────────────────────

    void BuildTrafficLights()
    {
        // Перекрёстки примерно через каждые 110–130 единиц пути
        float[] tlPositions = { 85f, 215f, 350f, 490f, 630f };
        float[] tlPhases    = { 0f, 4.5f, 2.2f, 7.1f, 1.8f };

        for (int i = 0; i < tlPositions.Length; i++)
        {
            var tl = new TrafficLight { x = tlPositions[i], phase = tlPhases[i] };
            tl.go = BuildOneTrafficLight(tlPositions[i], tlPhases[i], out tl.redMat, out tl.yellowMat, out tl.greenMat);
            trafficLights.Add(tl);
        }
    }

    GameObject BuildOneTrafficLight(float dist, float phase, out Material redM, out Material yellowM, out Material greenM)
    {
        Color darkMetal = new Color(0.13f, 0.14f, 0.18f);
        var root = Node3D("TrafficLight_" + Mathf.RoundToInt(dist), null, Vector3.zero);

        redM = null; yellowM = null; greenM = null;

        // Два столба — по обе стороны дороги
        for (int side = -1; side <= 1; side += 2)
        {
            float sx = side * 3.75f;
            var pole = Node3D("TLPole" + side, root, new Vector3(sx, 0f, 0f));
            Cyl3D("Pole", pole, new Vector3(0f, 2.1f, 0f), new Vector3(0.11f, 2.1f, 0.11f), darkMetal, Vector3.zero);
            Cube3D("Box", pole, new Vector3(0f, 4.4f, 0f), new Vector3(0.42f, 1.15f, 0.38f), darkMetal);

            // Три лампы — лицевая сторона смотрит назад (z = -0.20f) → навстречу водителю
            var rGo = Sphere3D("LampR", pole, new Vector3(0f, 4.90f, -0.20f), new Vector3(0.18f, 0.18f, 0.12f), new Color(0.9f, 0.1f, 0.1f), true);
            var yGo = Sphere3D("LampY", pole, new Vector3(0f, 4.42f, -0.20f), new Vector3(0.18f, 0.18f, 0.12f), new Color(0.9f, 0.75f, 0.0f), false);
            var gGo = Sphere3D("LampG", pole, new Vector3(0f, 3.95f, -0.20f), new Vector3(0.18f, 0.18f, 0.12f), new Color(0.1f, 0.85f, 0.2f), false);

            if (side == -1)
            {
                // Уникальные материалы — только для левого столба, ими управляет UpdateTrafficLightColors
                redM    = new Material(rGo.GetComponent<Renderer>().sharedMaterial);
                yellowM = new Material(yGo.GetComponent<Renderer>().sharedMaterial);
                greenM  = new Material(gGo.GetComponent<Renderer>().sharedMaterial);
                rGo.GetComponent<Renderer>().sharedMaterial = redM;
                yGo.GetComponent<Renderer>().sharedMaterial = yellowM;
                gGo.GetComponent<Renderer>().sharedMaterial = greenM;
            }
        }

        // Поперечная перекладина над дорогой
        Cube3D("Beam", root, new Vector3(0f, 5.0f, 0f), new Vector3(7.6f, 0.14f, 0.14f), darkMetal);

        // Разметка перекрёстка — крест из полос
        for (int dir = 0; dir < 2; dir++)
        {
            float ang = dir * 90f;
            CubeRot3D("CrossLine" + dir, root, new Vector3(0f, 0.02f, 0f),
                new Vector3(7.3f, 0.02f, 1.0f), new Vector3(0f, ang, 0f),
                new Color(0.95f, 0.92f, 0.82f));
        }

        return root.gameObject;
    }

    // ─── Знаки ограничения скорости 20 км/ч ────────────────────────────────

    void BuildSpeedSigns20()
    {
        // Перед каждым лежачим полицейским (тип 0)
        for (int i = 0; i < hazards.Count; i++)
        {
            if (hazards[i].type != 0) continue;
            float signX = hazards[i].x - 22f; // 22 ед. до бампа
            if (signX < 0f) signX = 2f;
            var sg = new SpeedSign20 { x = signX };
            sg.go = BuildOneSpeedSign20(signX);
            speedSigns20.Add(sg);
        }
    }

    GameObject BuildOneSpeedSign20(float dist)
    {
        Color post = new Color(0.14f, 0.15f, 0.19f);
        var root = Node3D("Sign20_" + Mathf.RoundToInt(dist), null, Vector3.zero);
        // Столб — на правой обочине, виден водителю
        Cyl3D("Pole", root, new Vector3(3.9f, 1.2f, 0f), new Vector3(0.08f, 1.2f, 0.08f), post, Vector3.zero);
        // Красная кайма (чуть больше, рисуется первой → под белым кругом)
        Sphere3D("SignRim", root, new Vector3(3.9f, 2.55f, 0f), new Vector3(0.82f, 0.82f, 0.10f),
            new Color(0.85f, 0.12f, 0.12f));
        // Белый круг сверху
        Sphere3D("SignBase", root, new Vector3(3.9f, 2.55f, 0.01f), new Vector3(0.72f, 0.72f, 0.08f),
            new Color(0.96f, 0.96f, 0.94f));
        // Текст "20" — смотрит навстречу водителю (вдоль дороги, lface = Z-)
        Text3D("SpeedNum", root, new Vector3(3.9f, 2.55f, -0.07f), new Vector3(0f, 180f, 0f),
            "20", 72, 0.14f, new Color(0.1f, 0.1f, 0.12f));
        return root.gameObject;
    }

    // ─── Пешеходные переходы ────────────────────────────────────────────────

    void BuildCrosswalks()
    {
        // Переходы расставлены по маршруту — не на каждой остановке
        int stopCount = stops.Count;
        for (int i = 0; i < stopCount - 1; i += 2) // через одну остановку
        {
            float a = stops[i].x;
            float b = stops[i + 1].x;
            float cwX = a + (b - a) * 0.35f;

            var cw = new Crosswalk { x = cwX };
            cw.go = BuildOneCrosswalk(cwX, out cw.pedRoot);
            cw.pedActive  = false;
            cw.pedTimer   = UnityEngine.Random.Range(8f, 20f);
            cw.pedProgress = 0f;
            cw.pedDir     = UnityEngine.Random.value > 0.5f ? 1 : -1;
            crosswalks.Add(cw);
        }
    }

    GameObject BuildOneCrosswalk(float dist, out Transform pedRootOut)
    {
        var root = Node3D("Crosswalk_" + Mathf.RoundToInt(dist), null, Vector3.zero);
        // Зебра — 5 белых полос поперёк дороги
        for (int k = -2; k <= 2; k++)
        {
            Cube3D("Strip" + k, root,
                new Vector3(0f, 0.022f, k * 0.72f),
                new Vector3(6.9f, 0.025f, 0.42f),
                new Color(0.95f, 0.93f, 0.86f));
        }
        // Дорожные знаки «пешеходный переход» с обеих сторон
        for (int side = -1; side <= 1; side += 2)
        {
            float sx = side * 4.4f;
            Color signPost = new Color(0.14f, 0.15f, 0.19f);
            Cyl3D("CWPole" + side, root, new Vector3(sx, 1.5f, 1.6f),
                new Vector3(0.08f, 1.5f, 0.08f), signPost, Vector3.zero);
            // Треугольный знак — жёлтый ромб
            CubeRot3D("CWSign" + side, root, new Vector3(sx, 3.1f, 1.6f),
                new Vector3(0.52f, 0.52f, 0.09f), new Vector3(0f, 0f, 45f),
                new Color(0.96f, 0.84f, 0.08f));
            // Силуэт пешехода на знаке
            Sphere3D("CWHead" + side, root, new Vector3(sx - side * 0.025f, 3.26f, 1.61f),
                new Vector3(0.09f, 0.09f, 0.04f), new Color(0.1f, 0.1f, 0.1f));
            Cube3D("CWBody" + side, root, new Vector3(sx - side * 0.025f, 3.08f, 1.61f),
                new Vector3(0.06f, 0.14f, 0.04f), new Color(0.1f, 0.1f, 0.1f));
        }

        // Пешеход (изначально скрыт, x-позиция меняется анимацией)
        var pedRoot = Node3D("CWPed", root, new Vector3(-3.6f, 0f, 0f));
        pedRootOut = pedRoot;
        pedRoot.gameObject.SetActive(false);

        int seed = Mathf.RoundToInt(dist);
        Color[] coats = {
            new Color(0.70f, 0.20f, 0.22f), new Color(0.18f, 0.30f, 0.52f),
            new Color(0.20f, 0.42f, 0.28f), new Color(0.44f, 0.26f, 0.48f),
            new Color(0.54f, 0.36f, 0.18f)
        };
        Color coat = coats[Mathf.Abs(seed) % coats.Length];
        Cyl3D("Legs", pedRoot, new Vector3(0f, 0.40f, 0f), new Vector3(0.28f, 0.40f, 0.28f),
            new Color(0.10f, 0.11f, 0.14f), Vector3.zero);
        Sphere3D("Coat", pedRoot, new Vector3(0f, 1.02f, 0f), new Vector3(0.54f, 0.68f, 0.44f), coat);
        Sphere3D("Head", pedRoot, new Vector3(0f, 1.55f, 0f), new Vector3(0.29f, 0.32f, 0.29f),
            new Color(0.78f, 0.62f, 0.48f));
        Cube3D("Hat", pedRoot, new Vector3(0f, 1.73f, 0f), new Vector3(0.31f, 0.11f, 0.31f),
            new Color(0.12f, 0.14f, 0.18f));

        return root.gameObject;
    }

    // ─── Обновление позиций светофоров, знаков, переходов ──────────────────

    void UpdateTrafficLightColors()
    {
        Color dimRed    = new Color(0.18f, 0.02f, 0.02f);
        Color dimYellow = new Color(0.18f, 0.15f, 0.0f);
        Color dimGreen  = new Color(0.02f, 0.18f, 0.04f);
        Color litRed    = new Color(1f, 0.05f, 0.05f);
        Color litYellow = new Color(1f, 0.85f, 0.0f);
        Color litGreen  = new Color(0.05f, 1f, 0.12f);

        foreach (var tl in trafficLights)
        {
            if (tl.redMat == null) continue;
            int s = TLState(tl);
            tl.redMat.color    = s == 2 ? litRed    : dimRed;
            tl.yellowMat.color = s == 1 ? litYellow : dimYellow;
            tl.greenMat.color  = s == 0 ? litGreen  : dimGreen;
            SetEmission(tl.redMat,    s == 2, litRed    * 3.5f);
            SetEmission(tl.yellowMat, s == 1, litYellow * 3.5f);
            SetEmission(tl.greenMat,  s == 0, litGreen  * 3.5f);
        }
    }

    void SetEmission(Material m, bool on, Color c)
    {
        if (m == null) return;
        if (on) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c); }
        else    { m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
    }

    void UpdateCrosswalks(float dt)
    {
        foreach (var cw in crosswalks)
        {
            if (!cw.go) continue;
            if (!cw.pedActive)
            {
                cw.pedTimer -= dt;
                if (cw.pedTimer <= 0f)
                {
                    cw.pedActive   = true;
                    cw.pedProgress = 0f;
                    cw.pedDir      = UnityEngine.Random.value > 0.5f ? 1 : -1;
                    cw.pedTimer    = UnityEngine.Random.Range(12f, 28f);
                    if (cw.pedRoot) cw.pedRoot.gameObject.SetActive(true);
                }
            }
            else
            {
                cw.pedProgress += dt * 0.28f; // скорость пешехода
                if (cw.pedProgress >= 1f)
                {
                    cw.pedActive = false;
                    if (cw.pedRoot) cw.pedRoot.gameObject.SetActive(false);
                }
                else if (cw.pedRoot)
                {
                    float xPos = Mathf.Lerp(-3.6f, 3.6f, cw.pedProgress) * cw.pedDir;
                    cw.pedRoot.localPosition = new Vector3(xPos, 0f, 0f);
                }
            }
        }
    }

    void UpdateExtraObjectPositions()
    {
        foreach (var tl in trafficLights)
        {
            if (!tl.go) continue;
            float tz = tl.x - travelled;
            tl.go.transform.position = new Vector3(RoadOffset(tl.x), 0f, tz);
            tl.go.transform.rotation = Quaternion.Euler(0f, RoadHeading(tl.x), 0f);
            tl.go.SetActive(tz > -18f && tz < 185f);
        }
        foreach (var sg in speedSigns20)
        {
            if (!sg.go) continue;
            float sz = sg.x - travelled;
            sg.go.transform.position = new Vector3(RoadOffset(sg.x), 0f, sz);
            sg.go.transform.rotation = Quaternion.Euler(0f, RoadHeading(sg.x), 0f);
            sg.go.SetActive(sz > -18f && sz < 185f);
        }
        foreach (var cw in crosswalks)
        {
            if (!cw.go) continue;
            float cz = cw.x - travelled;
            cw.go.transform.position = new Vector3(RoadOffset(cw.x), 0f, cz);
            cw.go.transform.rotation = Quaternion.Euler(0f, RoadHeading(cw.x), 0f);
            cw.go.SetActive(cz > -18f && cz < 185f);
        }

        // Конечная площадка
        if (terminalGo && stops.Count > 0)
        {
            float tx = stops[stops.Count - 1].x + 18f;
            float tz = tx - travelled;
            terminalGo.transform.position = new Vector3(RoadOffset(tx), 0f, tz);
            terminalGo.transform.rotation = Quaternion.Euler(0f, RoadHeading(tx), 0f);
            terminalGo.SetActive(tz > -25f && tz < 200f);
        }
    }

    void UpdateAllObjects()
    {
        UpdateObjectsPositions();
        UpdateExtraObjectPositions();
    }

    // ─── Конечная площадка ──────────────────────────────────────────────────

    void BuildTerminalSquare()
    {
        if (stops.Count == 0) return;
        float tx = stops[stops.Count - 1].x + 18f;
        var root = Node3D("Terminal", null, Vector3.zero);
        terminalGo = root.gameObject;

        // Площадка
        Cube3D("Square", root, new Vector3(0f, -0.03f, 0f),
            new Vector3(28f, 0.08f, 22f), new Color(0.12f, 0.13f, 0.16f));
        for (int i = -1; i <= 1; i++)
            Cube3D("ParkLine" + i, root, new Vector3(i * 5.5f, 0.02f, 0f),
                new Vector3(0.12f, 0.02f, 20f), new Color(0.85f, 0.82f, 0.70f));

        Color busBg = new Color(0.52f, 0.54f, 0.58f);
        for (int b = 0; b < 2; b++)
        {
            float bx = -5.5f + b * 5.5f;
            var bus = Node3D("ParkedBus" + b, root, new Vector3(bx, 0f, -4f));
            Cube3D("Body", bus, new Vector3(0f, 1.05f, 0f),  new Vector3(2.0f, 1.35f, 5.0f), busBg);
            Cube3D("Roof", bus, new Vector3(0f, 1.78f, 0f),  new Vector3(1.9f,  0.20f, 4.8f), busBg);
            Cube3D("Front",bus, new Vector3(0f, 1.05f, 2.52f),new Vector3(2.0f, 1.35f, 0.08f), new Color(0.09f,0.16f,0.24f));
        }

        Cyl3D("TermPole", root, new Vector3(10f, 1.4f, 0f), new Vector3(0.10f, 1.4f, 0.10f),
            new Color(0.14f, 0.15f, 0.18f), Vector3.zero);
        Cube3D("TermSign", root, new Vector3(10f, 2.95f, 0f), new Vector3(0.08f, 0.70f, 1.80f),
            new Color(0.08f, 0.18f, 0.30f));
        Text3D("TermText", root, new Vector3(9.94f, 2.95f, 0f), new Vector3(0f, 90f, 0f),
            "КОНЕЧНАЯ", 42, 0.075f, new Color(1f, 0.90f, 0.66f));
    }

    // ─── Машины трафика ─────────────────────────────────────────────────────

    void BuildTrafficCars()
    {
        Color[] carColors = {
            new Color(0.72f, 0.12f, 0.12f), new Color(0.12f, 0.28f, 0.62f),
            new Color(0.18f, 0.42f, 0.22f), new Color(0.60f, 0.58f, 0.52f),
            new Color(0.14f, 0.14f, 0.18f), new Color(0.72f, 0.68f, 0.22f),
            new Color(0.52f, 0.52f, 0.56f), new Color(0.68f, 0.38f, 0.14f)
        };

        // Встречные машины — едут навстречу
        for (int i = 0; i < 8; i++)
        {
            float startDist = i * 42f + Random.Range(-8f, 8f);
            var car = BuildOneCar("OncomingCar" + i, carColors[i % carColors.Length]);
            trafficCars.Add(new TrafficCar {
                root = car, lane = -1.75f, dist = startDist,
                speed = -(9.5f + Random.Range(0f, 3f)), parked = false
            });
        }

        // Попутные машины — едут вперёд медленнее маршрутки
        for (int i = 0; i < 4; i++)
        {
            float startDist = 30f + i * 55f + Random.Range(-10f, 10f);
            var car = BuildOneCar("SameDirCar" + i, carColors[(i + 3) % carColors.Length]);
            trafficCars.Add(new TrafficCar {
                root = car, lane = 1.75f, dist = startDist,
                speed = 5f + Random.Range(0f, 3f), parked = false
            });
        }

        // Припаркованные машины
        for (int i = 0; i < 6; i++)
        {
            int side = (i % 2 == 0) ? -1 : 1;
            float pd = 50f + i * 60f + Random.Range(-8f, 8f);
            float px = side * 7.2f;
            var car = BuildOneCar("ParkedCar" + i, carColors[(i + 1) % carColors.Length]);
            trafficCars.Add(new TrafficCar {
                root = car, lane = px, dist = pd,
                speed = 0f, parked = true, parkX = px, parkDist = pd
            });
        }
    }

    Transform BuildOneCar(string name, Color bodyColor)
    {
        Color dark  = new Color(0.10f, 0.11f, 0.14f);
        Color glass = new Color(0.14f, 0.22f, 0.30f);
        var root = Node3D(name, null, Vector3.zero);

        Cube3D("Body",  root, new Vector3(0f, 0.62f, 0f),   new Vector3(1.65f, 0.72f, 3.60f), bodyColor, false, 0.1f, 0.55f);
        Cube3D("Cabin", root, new Vector3(0f, 1.18f, -0.3f), new Vector3(1.52f, 0.52f, 2.00f), bodyColor, false, 0.1f, 0.55f);
        Cube3D("Skirt", root, new Vector3(0f, 0.28f, 0f),   new Vector3(1.74f, 0.28f, 3.68f), dark);
        Cube3D("WindF", root, new Vector3(0f, 1.22f,  0.75f), new Vector3(1.42f, 0.42f, 0.06f), glass);
        Cube3D("WindR", root, new Vector3(0f, 1.22f, -1.35f), new Vector3(1.42f, 0.38f, 0.06f), glass);
        Sphere3D("HLL", root, new Vector3(-0.70f, 0.62f,  1.84f), new Vector3(0.20f, 0.14f, 0.10f), new Color(1f, 0.88f, 0.60f), true);
        Sphere3D("HLR", root, new Vector3( 0.70f, 0.62f,  1.84f), new Vector3(0.20f, 0.14f, 0.10f), new Color(1f, 0.88f, 0.60f), true);
        Sphere3D("TLL", root, new Vector3(-0.70f, 0.62f, -1.84f), new Vector3(0.18f, 0.12f, 0.08f), new Color(0.9f, 0.08f, 0.08f), true);
        Sphere3D("TLR", root, new Vector3( 0.70f, 0.62f, -1.84f), new Vector3(0.18f, 0.12f, 0.08f), new Color(0.9f, 0.08f, 0.08f), true);

        float[] wx = { -0.76f, 0.76f, -0.76f, 0.76f };
        float[] wz = { -1.18f, -1.18f, 1.18f, 1.18f };
        for (int i = 0; i < 4; i++)
        {
            var piv = Node3D("WP" + i, root, new Vector3(wx[i], 0.38f, wz[i]));
            Cyl3D("T", piv, Vector3.zero, new Vector3(0.78f, 0.14f, 0.78f),
                new Color(0.05f, 0.05f, 0.06f), new Vector3(0f, 0f, 90f));
            Cyl3D("H", piv, new Vector3(wx[i] > 0 ? 0.08f : -0.08f, 0f, 0f),
                new Vector3(0.42f, 0.15f, 0.42f), new Color(0.52f, 0.54f, 0.58f), new Vector3(0f, 0f, 90f));
        }
        return root;
    }

    void UpdateTrafficCars(float dt)
    {
        float maxDist = stops.Count > 0 ? stops[stops.Count - 1].x + 60f : 400f;
        foreach (var tc in trafficCars)
        {
            if (!tc.root) continue;
            if (!tc.parked)
            {
                tc.dist += tc.speed * dt;
                if (tc.speed > 0f && tc.dist > maxDist + 30f) tc.dist = -30f;
                if (tc.speed < 0f && tc.dist < -50f)          tc.dist = maxDist + 30f;
            }
            float useDist = tc.parked ? tc.parkDist : tc.dist;
            float z = useDist - travelled;
            float wx2 = tc.parked ? tc.parkX : (tc.lane + RoadOffset(useDist));
            tc.root.position = new Vector3(wx2, 0f, z);
            float heading = RoadHeading(useDist);
            float yaw = tc.speed < 0f ? heading + 180f : heading;
            tc.root.rotation = Quaternion.Euler(0f, yaw, 0f);
            tc.root.gameObject.SetActive(z > -20f && z < 180f);
        }
    }

    // ─── Заправочные станции ─────────────────────────────────────────────────

    void BuildGasStations()
    {
        // 3 заправки на маршруте с правой стороны
        float lastX = stops.Count > 0 ? stops[stops.Count - 1].x : 300f;
        float[] positions = {
            lastX * 0.2f,    // первая заправка на 20% маршрута
            lastX * 0.5f,    // вторая заправка на 50% маршрута  
            lastX * 0.8f     // третья заправка на 80% маршрута
        };

        for (int i = 0; i < positions.Length; i++)
        {
            var gs = new GasStation { 
                x = positions[i],
                canEnter = false,
                entered = false,
                used = false
            };
            gs.go = BuildOneGasStation(positions[i]);
            gasStations.Add(gs);
        }
    }

    GameObject BuildOneGasStation(float dist)
    {
        Color canopy = new Color(0.86f, 0.16f, 0.12f);   // красная крыша
        Color pole   = new Color(0.14f, 0.15f, 0.19f);
        Color ground = new Color(0.15f, 0.16f, 0.20f);

        var root = Node3D("GasStation_" + Mathf.RoundToInt(dist), null, Vector3.zero);

        // Площадка заправки
        Cube3D("Pad", root, new Vector3(-8f, -0.02f, 0f), new Vector3(10f, 0.06f, 10f), ground);

        // Навес
        Cyl3D("PoleL", root, new Vector3(-6.5f, 2.0f, -2.8f), new Vector3(0.18f, 2.0f, 0.18f), pole, Vector3.zero);
        Cyl3D("PoleR", root, new Vector3(-6.5f, 2.0f,  2.8f), new Vector3(0.18f, 2.0f, 0.18f), pole, Vector3.zero);
        Cube3D("Canopy",  root, new Vector3(-8f, 4.1f, 0f), new Vector3(10f, 0.22f, 7f), canopy);
        Cube3D("Canopy2", root, new Vector3(-8f, 4.3f, 0f), new Vector3(9.6f, 0.10f, 6.6f), new Color(1f, 0.3f, 0.26f));

        // Колонки (2 штуки)
        for (int k = -1; k <= 1; k += 2)
        {
            Cube3D("Pump" + k, root, new Vector3(-7.5f, 0.65f, k * 1.8f),
                new Vector3(0.60f, 1.30f, 0.42f), new Color(0.90f, 0.90f, 0.86f));
            Cube3D("PumpTop" + k, root, new Vector3(-7.5f, 1.42f, k * 1.8f),
                new Vector3(0.52f, 0.18f, 0.36f), new Color(0.3f, 0.6f, 1f), true);
            // Шланг
            Cube3D("Hose" + k, root, new Vector3(-7.1f, 0.65f, k * 1.8f + 0.22f),
                new Vector3(0.06f, 0.80f, 0.06f), new Color(0.1f, 0.1f, 0.12f));
        }

        // Вывеска АЗС
        Cyl3D("SignPole", root, new Vector3(-10.5f, 2.2f, 0f), new Vector3(0.12f, 2.2f, 0.12f), pole, Vector3.zero);
        Cube3D("SignBoard", root, new Vector3(-10.5f, 4.6f, 0f), new Vector3(0.1f, 1.1f, 2.6f),
            new Color(0.86f, 0.16f, 0.12f));
        Text3D("SignText", root, new Vector3(-10.44f, 4.6f, 0f), new Vector3(0f, 90f, 0f),
            "АЗС", 52, 0.11f, new Color(1f, 0.95f, 0.80f));

        // Маленький магазин
        Cube3D("Shop", root, new Vector3(-12.5f, 1.5f, 0f), new Vector3(4f, 3f, 6f),
            new Color(0.88f, 0.86f, 0.80f));
        Cube3D("ShopRoof", root, new Vector3(-12.5f, 3.1f, 0f), new Vector3(4.3f, 0.18f, 6.3f), canopy);
        Cube3D("ShopDoor", root, new Vector3(-10.6f, 0.9f, 0f), new Vector3(0.08f, 1.8f, 1.2f),
            new Color(0.2f, 0.35f, 0.5f));

        return root.gameObject;
    }

    void UpdateGasStationPositions()
    {
        foreach (var gs in gasStations)
        {
            if (!gs.go) continue;
            float gz = gs.x - travelled;
            // Смещение вправо на 5 метров для заправок с правой стороны дороги
            float roadX = RoadOffset(gs.x) + 5f;
            gs.go.transform.position = new Vector3(roadX, 0f, gz);
            gs.go.transform.rotation = Quaternion.Euler(0f, RoadHeading(gs.x), 0f);
            gs.go.SetActive(gz > -25f && gz < 200f);
        }
    }
}
