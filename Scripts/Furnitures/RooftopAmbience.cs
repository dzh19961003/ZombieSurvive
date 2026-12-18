using Godot;
using System;

public partial class RooftopAmbience : Node2D
{
    private const string TexDir = "res://Assets/Images/Base/";
    private const float MapWidth = 1080f;
    private const float MapHeight = 3290f;

    private const float BirdCycleDuration = 48.0f;
    private static readonly float[] BirdStageTriggerTimes = { 3.5f, 19.5f, 35.5f };
    private const int MaxNightLeaves = 7;
    private const int MaxRainLeaves = 9;

    // 10:30 upper-left sun direction -> lower-right shadow offset (~39 deg)
    private static readonly Vector2 SunShadowDir = new Vector2(0.77f, 0.64f);
    private static readonly Vector2 ChimneyCapCenter = new Vector2(470.1f, 308.3f);
    private static readonly Vector2 ChimneyRimPos = new Vector2(470.1f, 293.5f);
    private static readonly Vector2 RadioDialCenter = new Vector2(287.5f, 680.5f);
    private static readonly Vector2 RadioLedPos = new Vector2(248.5f, 678.0f);
    private static readonly Vector2 RadioWaveOrigin = new Vector2(259.0f, 672.0f);
    private static readonly Vector2 GuitarNoteOrigin = new Vector2(722.0f, 978.0f);

    // Exact bulb centers of Warehouse and Door night textures mapped to Base world coordinates
    private static readonly Vector2 WarehouseLampPos = new Vector2(344.6f, 452.5f);
    private static readonly Vector2 DoorLampPos = new Vector2(826.9f, 452.0f);

    private struct BirdAgent
    {
        public bool Active;
        public bool ShadowOnly;
        public Vector2 Pos;
        public Vector2 Velocity;
        public float BaseAngle;
        public float Altitude;
        public float Scale;
        public float FlapTimer;
        public float FlapSpeed;
        public float GlideCycle;
        public float GlideDuration;
        public float BankPhase;
        public int Frame;
        public Sprite2D Body;
        public Sprite2D Shadow;
    }

    private struct LeafParticle
    {
        public bool Active;
        public Vector2 Pos;
        public Vector2 BaseVel;
        public int Variant;
        public float Scale;
        public float Angle;
        public float SpinSpeed;
        public float TumblePhase;
        public float TumbleSpeed;
        public float SwayPhase;
        public float HeightOffset;
        public float Alpha;
    }

    private struct VaporWisp
    {
        public bool Active;
        public Vector2 Pos;
        public float Age;
        public float Lifetime;
        public float StartRadius;
        public float EndRadius;
        public float DriftSeed;
    }

    private struct DustMote
    {
        public Vector2 Pos;
        public float Radius;
        public float Phase;
        public float Speed;
        public float BaseAlpha;
    }

    private struct MusicNote
    {
        public bool Active;
        public Vector2 Pos;
        public float Age;
        public float Lifetime;
        public float SwaySeed;
        public bool DoubleBeam;
        public float Scale;
    }

    private struct MothAgent
    {
        public Vector2 LampCenter;
        public Vector2 Pos;
        public float Angle;
        public float RadiusX;
        public float RadiusY;
        public float FreqX;
        public float FreqY;
        public float PhaseX;
        public float PhaseY;
        public float RadialBreathFreq;
        public float RadialBreathSeed;
        public float FlutterFreq;
        public float FlutterSeed;
        public float SizeScale;
    }

    private struct RainDrop
    {
        public Vector2 Pos;
        public Vector2 Vel;
        public float Length;
        public float Width;
        public float Alpha;
        public float SplashOffsetY;
        public bool Foreground;
    }

    private struct RainSplash
    {
        public bool Active;
        public Vector2 Pos;
        public float Age;
        public float Lifetime;
        public float MaxRadius;
        public float Alpha;
    }

    private partial class CallbackDrawLayer : Node2D
    {
        public Action<Node2D> DrawCallback;

        public override void _Draw()
        {
            DrawCallback?.Invoke(this);
        }
    }

    private readonly RandomNumberGenerator _rng = new();
    private readonly BirdAgent[] _birds = new BirdAgent[10];
    private readonly LeafParticle[] _leaves = new LeafParticle[14];
    private readonly VaporWisp[] _vapors = new VaporWisp[7];
    private readonly DustMote[] _motes = new DustMote[18];
    private readonly MusicNote[] _notes = new MusicNote[6];
    private readonly MothAgent[] _moths = new MothAgent[4];

    // Light-to-moderate rain ("小雨不到中雨"): 82 mid-ground drops + 38 foreground drops across visible window + 34 ground ripples
    private readonly RainDrop[] _rainDrops = new RainDrop[120];
    private readonly RainSplash[] _rainSplashes = new RainSplash[34];

    private CallbackDrawLayer _surfaceLayer;
    private Node2D _shadowContainer;
    private Polygon2D _cloudShadowPoly;
    private ShaderMaterial _cloudMaterial;
    private Polygon2D _rainOvercastPoly;
    private Polygon2D _nightMistPoly;
    private ShaderMaterial _nightMistMaterial;
    private CallbackDrawLayer _airLayer;
    private CallbackDrawLayer _rainForegroundLayer;
    private Node2D _birdSkyContainer;

    private ShaderMaterial _bgFoliageMaterial;
    private ShaderMaterial _tentWindMaterial;
    private ShaderMaterial _clothesWindMaterial;
    private Camera2D _camera;
    private Node2D _heroGuitar;
    private AudioStreamPlayer _morningGuitarAudio;

    private Texture2D _sparrowStrip;
    private Texture2D _birdShadowStrip;
    private Texture2D _leafAtlas;

    private bool _isNight;
    private bool _isRainyDay;
    private bool _initializedMode;
    private float _timeSec;
    private float _gustStrength = 1.0f;
    private float _birdCycleTime;
    private int _birdStageIndex;
    private float _leafSpawnCooldown = 0.6f;
    private float _vaporSpawnCooldown = 0.4f;
    private float _noteSpawnCooldown = 0.8f;

    public override void _Ready()
    {
        _rng.Randomize();

        _sparrowStrip = GD.Load<Texture2D>(TexDir + "rooftop_sparrow_strip.png");
        _birdShadowStrip = GD.Load<Texture2D>(TexDir + "rooftop_bird_shadow_strip.png");
        _leafAtlas = GD.Load<Texture2D>(TexDir + "rooftop_autumn_leaves.png");

        BuildLayers();
        BindSceneMaterials();
        InitDustMotes();
        InitLampMoths();
        InitRainDrops(0f);

        bool night = GameManager.Instance?.CurrentTimePeriod == 3;
        bool rainy = GameManager.Instance?.IsRaining == true;
        ApplyEnvironmentMode(night, rainy);
    }

    private void BuildLayers()
    {
        var fullQuad = new Vector2[]
        {
            new(0f, 0f),
            new(MapWidth, 0f),
            new(MapWidth, MapHeight),
            new(0f, MapHeight)
        };
        var fullUv = new Vector2[]
        {
            new(0f, 0f),
            new(1f, 0f),
            new(1f, 1f),
            new(0f, 1f)
        };

        // 1. Surface layer (z_index = 1: sunny chimney/radio details, rainy ground ripples, or night lamp moths)
        _surfaceLayer = new CallbackDrawLayer
        {
            Name = "SurfaceFxLayer",
            ZIndex = 1,
            DrawCallback = DrawSurfaceEffects
        };
        AddChild(_surfaceLayer);

        _shadowContainer = new Node2D
        {
            Name = "BirdShadows",
            ZIndex = 1
        };
        AddChild(_shadowContainer);

        // 2a. Sunny morning drifting overhead cloud shadow (disabled during rain and night)
        _cloudMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(TexDir + "rooftop_cloud_shadow.gdshader")
        };
        _cloudMaterial.SetShaderParameter("world_size", new Vector2(MapWidth, MapHeight));
        _cloudMaterial.SetShaderParameter("shadow_strength", 0.92f);

        _cloudShadowPoly = new Polygon2D
        {
            Name = "CloudShadowOverlay",
            ZIndex = 1,
            Material = _cloudMaterial,
            Polygon = fullQuad,
            UV = fullUv,
            Color = Colors.White
        };
        AddChild(_cloudShadowPoly);

        // 2b. Gloomy cold overcast color-grading & desaturation for daytime rain (constant, zero brightness flicker)
        var overcastGloomMat = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(TexDir + "rooftop_rain_gloom.gdshader")
        };
        _rainOvercastPoly = new Polygon2D
        {
            Name = "RainOvercastTint",
            ZIndex = 1,
            Visible = false,
            Material = overcastGloomMat,
            Polygon = fullQuad,
            Color = Colors.White
        };
        AddChild(_rainOvercastPoly);

        // 2c. Night breeze thin mist veil
        _nightMistMaterial = new ShaderMaterial
        {
            Shader = GD.Load<Shader>(TexDir + "rooftop_night_mist.gdshader")
        };
        _nightMistMaterial.SetShaderParameter("world_size", new Vector2(MapWidth, MapHeight));

        _nightMistPoly = new Polygon2D
        {
            Name = "NightMistOverlay",
            ZIndex = 1,
            Visible = false,
            Material = _nightMistMaterial,
            Polygon = fullQuad,
            UV = fullUv,
            Color = Colors.White
        };
        AddChild(_nightMistPoly);

        // 3. Airborne leaves, mid-ground rain streaks, sunny dust motes, and acoustic guitar notes (z_index = 1, below MatureTip z=2)
        _airLayer = new CallbackDrawLayer
        {
            Name = "AirFxLayer",
            ZIndex = 1,
            DrawCallback = DrawAirEffects
        };
        AddChild(_airLayer);

        // 4a. Closer foreground rain streaks covering the full scene (z_index = 3)
        _rainForegroundLayer = new CallbackDrawLayer
        {
            Name = "RainForegroundLayer",
            ZIndex = 3,
            Visible = false,
            DrawCallback = DrawForegroundRain
        };
        AddChild(_rainForegroundLayer);

        // 4b. Flying autumn birds overhead (sunny morning only, z_index = 3)
        _birdSkyContainer = new Node2D
        {
            Name = "BirdSkyLayer",
            ZIndex = 3
        };
        AddChild(_birdSkyContainer);

        for (int i = 0; i < _birds.Length; i++)
        {
            var shadow = new Sprite2D
            {
                Texture = _birdShadowStrip,
                Hframes = 6,
                Visible = false
            };
            _shadowContainer.AddChild(shadow);

            var body = new Sprite2D
            {
                Texture = _sparrowStrip,
                Hframes = 6,
                Visible = false
            };
            _birdSkyContainer.AddChild(body);

            _birds[i].Shadow = shadow;
            _birds[i].Body = body;
        }
    }

    private void BindSceneMaterials()
    {
        var baseRoot = GetParent();
        if (baseRoot == null) return;

        _camera = baseRoot.GetNodeOrNull<Camera2D>("Camera2D");
        _heroGuitar = baseRoot.GetNodeOrNull<Node2D>("HeroActivities/HeroGuitar");
        _morningGuitarAudio = baseRoot.GetNodeOrNull<AudioStreamPlayer>("MorningGuitar");

        if (baseRoot.GetNodeOrNull<Sprite2D>("Bg") is { } bg)
        {
            _bgFoliageMaterial = bg.Material as ShaderMaterial;
            if (_bgFoliageMaterial == null)
            {
                _bgFoliageMaterial = new ShaderMaterial
                {
                    Shader = GD.Load<Shader>(TexDir + "bg_foliage_wind.gdshader")
                };
                bg.Material = _bgFoliageMaterial;
            }
        }

        if (baseRoot.GetNodeOrNull<Sprite2D>("Tent/Tent") is { } tentSprite)
            _tentWindMaterial = tentSprite.Material as ShaderMaterial;

        if (baseRoot.GetNodeOrNull<Sprite2D>("Clothes") is { } clothesSprite)
            _clothesWindMaterial = clothesSprite.Material as ShaderMaterial;
    }

    public void SetEnvironmentMode(bool isNight, bool isRainyDay)
    {
        if (_initializedMode && _isNight == isNight && _isRainyDay == isRainyDay)
        {
            UpdateWindShaders();
            return;
        }
        ApplyEnvironmentMode(isNight, isRainyDay);
    }

    public void SetNightMode(bool isNight) =>
        SetEnvironmentMode(isNight, !isNight && GameManager.Instance?.IsRainyDay == true);

    public void SetMorningActive(bool morningActive) => SetNightMode(!morningActive);

    private void ApplyEnvironmentMode(bool isNight, bool isRainyDay)
    {
        _initializedMode = true;
        _isNight = isNight;
        _isRainyDay = isRainyDay;

        bool sunnyMorning = !_isNight && !_isRainyDay;

        // Rainy daytime disables cloud brightness fluctuations and all birds
        _cloudShadowPoly.Visible = sunnyMorning;
        _shadowContainer.Visible = sunnyMorning;
        _birdSkyContainer.Visible = sunnyMorning;

        _rainOvercastPoly.Visible = _isRainyDay && !_isNight;
        _rainForegroundLayer.Visible = _isRainyDay;

        _nightMistPoly.Visible = _isNight;

        ClearActiveBirds();
        ClearParticles();
        if (_isRainyDay) InitRainDrops(GetViewTopY());

        if (_isNight)
        {
            for (int i = 0; i < 4; i++)
                SpawnNightPeripheralLeaf(prewarmInsideView: true);
            _leafSpawnCooldown = _rng.RandfRange(1.6f, 2.6f);
        }
        else if (_isRainyDay)
        {
            // Seed 5 rain-weighted wet leaves falling steeply across the scene
            for (int i = 0; i < 5; i++)
                SpawnRainWetLeaf(prewarmInsideView: true);
            _leafSpawnCooldown = _rng.RandfRange(1.2f, 2.0f);
        }
        else
        {
            _birdCycleTime = 0f;
            _birdStageIndex = 0;
            for (int i = 0; i < 7; i++)
                SpawnMorningLeaf(prewarmInsideView: true);
            for (int i = 0; i < 2; i++)
                SpawnVaporWisp(initialAge: i * 1.1f);
            _leafSpawnCooldown = 0.6f;
        }

        UpdateWindShaders();
    }

    private void ClearActiveBirds()
    {
        for (int i = 0; i < _birds.Length; i++)
        {
            _birds[i].Active = false;
            if (_birds[i].Body != null) _birds[i].Body.Visible = false;
            if (_birds[i].Shadow != null) _birds[i].Shadow.Visible = false;
        }
    }

    private void ClearParticles()
    {
        for (int i = 0; i < _leaves.Length; i++) _leaves[i].Active = false;
        for (int i = 0; i < _vapors.Length; i++) _vapors[i].Active = false;
        for (int i = 0; i < _notes.Length; i++) _notes[i].Active = false;
        for (int i = 0; i < _rainSplashes.Length; i++) _rainSplashes[i].Active = false;
    }

    private void InitDustMotes()
    {
        for (int i = 0; i < _motes.Length; i++)
        {
            _motes[i] = new DustMote
            {
                Pos = new Vector2(_rng.RandfRange(120f, 960f), _rng.RandfRange(220f, 1820f)),
                Radius = _rng.RandfRange(1.6f, 3.3f),
                Phase = _rng.RandfRange(0f, Mathf.Tau),
                Speed = _rng.RandfRange(0.45f, 0.95f),
                BaseAlpha = _rng.RandfRange(0.14f, 0.28f)
            };
        }
    }

    private void InitLampMoths()
    {
        Vector2[] centers = { WarehouseLampPos, WarehouseLampPos, DoorLampPos, DoorLampPos };
        for (int i = 0; i < _moths.Length; i++)
        {
            bool primary = (i % 2) == 0;
            _moths[i] = new MothAgent
            {
                LampCenter = centers[i] + new Vector2(0f, primary ? 4.5f : 10.0f),
                Pos = centers[i],
                Angle = 0f,
                RadiusX = primary ? _rng.RandfRange(15f, 20f) : _rng.RandfRange(21f, 27f),
                RadiusY = primary ? _rng.RandfRange(9.5f, 13f) : _rng.RandfRange(13f, 17.5f),
                FreqX = _rng.RandfRange(1.85f, 2.55f) * (primary ? 1f : -1f),
                FreqY = _rng.RandfRange(2.70f, 3.60f),
                PhaseX = _rng.RandfRange(0f, Mathf.Tau),
                PhaseY = _rng.RandfRange(0f, Mathf.Tau),
                RadialBreathFreq = _rng.RandfRange(0.55f, 0.92f),
                RadialBreathSeed = _rng.RandfRange(0f, Mathf.Tau),
                FlutterFreq = _rng.RandfRange(23f, 29f),
                FlutterSeed = _rng.RandfRange(0f, Mathf.Tau),
                SizeScale = primary ? 0.95f : 0.78f
            };
        }
    }

    public override void _Process(double delta)
    {
        if (!IsVisibleInTree()) return;

        float dt = Mathf.Min((float)delta, 0.05f);
        _timeSec += dt;

        float waveA = 0.5f + 0.5f * Mathf.Sin(_timeSec * (_isNight ? 0.30f : (_isRainyDay ? 0.52f : 0.42f)));
        float waveB = 0.5f + 0.5f * Mathf.Cos(_timeSec * (_isNight ? 0.17f : (_isRainyDay ? 0.29f : 0.23f)) + 1.15f);
        float gustPulse = Mathf.Pow(waveA * waveB, 1.5f);
        _gustStrength = _isNight
            ? (0.58f + 0.42f * gustPulse)
            : (_isRainyDay ? (0.94f + 0.52f * gustPulse) : (0.80f + 0.72f * gustPulse));

        UpdateWindShaders();

        if (_isRainyDay) UpdateRain(dt);
        if (_isNight)
        {
            _nightMistMaterial?.SetShaderParameter("time_sec", _timeSec);
            UpdateLampMoths(dt);
            UpdateLeaves(dt);
        }
        else if (_isRainyDay)
        {
            UpdateLeaves(dt);
            UpdateMusicNotes(dt);
        }
        else
        {
            _cloudMaterial?.SetShaderParameter("time_sec", _timeSec);
            UpdateBirds(dt);
            UpdateLeaves(dt);
            UpdateDustMotes(dt);
            UpdateVaporWisps(dt);
            UpdateMusicNotes(dt);
        }

        _surfaceLayer.QueueRedraw();
        _airLayer.QueueRedraw();
        if (_isRainyDay)
            _rainForegroundLayer.QueueRedraw();
    }

    private void UpdateWindShaders()
    {
        _bgFoliageMaterial?.SetShaderParameter("night_mode", _isNight);
        _bgFoliageMaterial?.SetShaderParameter("time_sec", _timeSec);
        _bgFoliageMaterial?.SetShaderParameter("wind_strength", _gustStrength);

        if (!_isNight)
        {
            _tentWindMaterial?.SetShaderParameter("time_sec", _timeSec);
            _tentWindMaterial?.SetShaderParameter("wind_strength", _gustStrength);
        }

        float clothesWind = _isRainyDay ? 0f : _isNight
            ? Mathf.Lerp(0.68f, 1.05f, (_gustStrength - 0.58f) / 0.42f)
            : Mathf.Lerp(0.88f, 1.42f, Mathf.Clamp((_gustStrength - 0.80f) / 0.72f, 0f, 1f));
        _clothesWindMaterial?.SetShaderParameter("wind_strength", clothesWind);
    }

    private float GetViewTopY()
    {
        if (_camera == null) return 0f;
        float centerY = _camera.GetScreenCenterPosition().Y;
        return Mathf.Clamp(centerY - 960f, 0f, MapHeight - 1920f);
    }

    #region Daytime Light-to-Moderate Full-Scene Rain & Ground Ripples
    private void InitRainDrops(float viewTop)
    {
        for (int i = 0; i < _rainDrops.Length; i++)
        {
            bool fg = i >= 82; // 82 mid-ground drops + 38 closer foreground drops
            ResetRainDrop(ref _rainDrops[i], fg, viewTop, randomYInsideWindow: true);
        }
    }

    private void ResetRainDrop(ref RainDrop d, bool fg, float viewTop, bool randomYInsideWindow)
    {
        d.Foreground = fg;
        float speedY = fg ? _rng.RandfRange(1280f, 1560f) : _rng.RandfRange(980f, 1240f);
        // ~11-13 deg steady autumn rain slant toward the right
        float speedX = speedY * _rng.RandfRange(0.18f, 0.23f);

        float y = randomYInsideWindow
            ? (viewTop + _rng.RandfRange(-140f, 2020f))
            : (viewTop - _rng.RandfRange(35f, 240f));
        float x = _rng.RandfRange(-360f, MapWidth + 80f);

        d.Pos = new Vector2(x, y);
        d.Vel = new Vector2(speedX, speedY);
        d.Length = fg ? _rng.RandfRange(46f, 68f) : _rng.RandfRange(28f, 44f);
        d.Width = fg ? _rng.RandfRange(1.45f, 1.85f) : _rng.RandfRange(1.05f, 1.35f);
        d.Alpha = fg ? _rng.RandfRange(0.24f, 0.36f) : _rng.RandfRange(0.16f, 0.27f);
        // Relative vertical travel inside view before hitting a rooftop/street surface
        d.SplashOffsetY = _rng.RandfRange(210f, 1890f);
    }

    private void UpdateRain(float dt)
    {
        float viewTop = GetViewTopY();
        float windDriftX = (_gustStrength - 1.0f) * 85f;

        for (int i = 0; i < _rainDrops.Length; i++)
        {
            ref RainDrop d = ref _rainDrops[i];
            float prevY = d.Pos.Y;
            d.Pos += new Vector2(d.Vel.X + windDriftX, d.Vel.Y) * dt;

            // Spawn subtle water splash ripple when mid-ground drops reach their surface impact Y
            if (!d.Foreground)
            {
                float impactY = viewTop + d.SplashOffsetY;
                if (prevY < impactY && d.Pos.Y >= impactY &&
                    d.Pos.X > 30f && d.Pos.X < MapWidth - 30f && _rng.Randf() < 0.48f)
                {
                    SpawnRainSplash(new Vector2(d.Pos.X, impactY));
                    ResetRainDrop(ref d, false, viewTop, randomYInsideWindow: false);
                    continue;
                }
            }

            // Keep rain seamlessly covering the active camera window even when dragging camera up/down
            if (d.Pos.Y > viewTop + 2060f || d.Pos.X > MapWidth + 180f)
            {
                ResetRainDrop(ref d, d.Foreground, viewTop, randomYInsideWindow: false);
            }
            else if (d.Pos.Y < viewTop - 280f)
            {
                d.Pos.Y += 2260f;
            }
        }

        for (int i = 0; i < _rainSplashes.Length; i++)
        {
            if (!_rainSplashes[i].Active) continue;
            ref RainSplash s = ref _rainSplashes[i];
            s.Age += dt;
            if (s.Age >= s.Lifetime)
                s.Active = false;
        }
    }

    private void SpawnRainSplash(Vector2 worldPos)
    {
        for (int i = 0; i < _rainSplashes.Length; i++)
        {
            if (_rainSplashes[i].Active) continue;
            _rainSplashes[i] = new RainSplash
            {
                Active = true,
                Pos = worldPos,
                Age = 0f,
                Lifetime = _rng.RandfRange(0.24f, 0.38f),
                MaxRadius = _rng.RandfRange(5.5f, 10.5f),
                Alpha = _rng.RandfRange(0.26f, 0.40f)
            };
            break;
        }
    }

    private void DrawRainSplashes(Node2D canvas)
    {
        for (int i = 0; i < _rainSplashes.Length; i++)
        {
            if (!_rainSplashes[i].Active) continue;
            ref RainSplash s = ref _rainSplashes[i];
            float t = s.Age / s.Lifetime;
            float r = Mathf.Lerp(1.6f, s.MaxRadius, Mathf.Sqrt(t));
            float fade = 1.0f - t;

            // Perspective-flattened elliptical water ripple matching ~60 deg rooftop pitch
            canvas.DrawSetTransform(s.Pos, 0f, new Vector2(1.0f, 0.48f));
            canvas.DrawArc(Vector2.Zero, r, 0f, Mathf.Tau, 14,
                new Color(0.86f, 0.93f, 1.0f, s.Alpha * fade), 1.15f, true);

            // Tiny initial splash crown droplets during the first 35% of impact
            if (t < 0.36f)
            {
                float bt = t / 0.36f;
                float lift = Mathf.Sin(bt * Mathf.Pi) * 4.2f;
                float spread = bt * 3.8f;
                canvas.DrawSetTransform(s.Pos, 0f, Vector2.One);
                Color dropCol = new Color(0.92f, 0.96f, 1.0f, s.Alpha * (1.0f - bt) * 1.1f);
                canvas.DrawCircle(new Vector2(-spread, -lift), 1.05f, dropCol);
                canvas.DrawCircle(new Vector2( spread * 0.9f, -lift * 0.85f), 0.95f, dropCol);
            }
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }

    private void DrawRainStreaks(Node2D canvas, bool foreground)
    {
        for (int i = 0; i < _rainDrops.Length; i++)
        {
            ref RainDrop d = ref _rainDrops[i];
            if (d.Foreground != foreground) continue;

            Vector2 dir = d.Vel.Normalized();
            Vector2 head = d.Pos;
            Vector2 mid = head - dir * (d.Length * 0.48f);
            Vector2 tail = head - dir * d.Length;

            // Two-segment tapered streak: crisp bright lower head + soft fading upper tail
            canvas.DrawLine(tail, mid, new Color(0.82f, 0.90f, 0.98f, d.Alpha * 0.42f), d.Width * 0.78f, true);
            canvas.DrawLine(mid, head, new Color(0.90f, 0.95f, 1.00f, d.Alpha), d.Width, true);
        }
    }

    private void DrawForegroundRain(Node2D canvas)
    {
        if (!_isRainyDay) return;
        DrawRainStreaks(canvas, foreground: true);
    }
    #endregion

    #region Night Lamp Moths (Warehouse & Door Only)
    private void UpdateLampMoths(float dt)
    {
        for (int i = 0; i < _moths.Length; i++)
        {
            ref MothAgent m = ref _moths[i];
            Vector2 prev = m.Pos;

            float radialScale = 0.62f + 0.46f * (0.5f + 0.5f * Mathf.Sin(_timeSec * m.RadialBreathFreq + m.RadialBreathSeed));
            float ox = m.RadiusX * radialScale * Mathf.Sin(_timeSec * m.FreqX + m.PhaseX)
                     + 4.2f * Mathf.Cos(_timeSec * 1.15f + m.PhaseY);
            float oy = m.RadiusY * radialScale * Mathf.Sin(_timeSec * m.FreqY + m.PhaseY)
                     + 2.8f * Mathf.Sin(_timeSec * 0.85f + m.PhaseX);

            m.Pos = m.LampCenter + new Vector2(ox, oy);
            Vector2 vel = m.Pos - prev;
            if (vel.LengthSquared() > 0.0001f)
                m.Angle = vel.Angle();
        }
    }

    private void DrawNightLampMoths(Node2D canvas)
    {
        for (int i = 0; i < _moths.Length; i++)
        {
            ref MothAgent m = ref _moths[i];
            float dist = m.Pos.DistanceTo(m.LampCenter);
            float lit = 1.0f - SmoothStep(6f, 31f, dist);
            Color wingCol = new Color(
                Mathf.Lerp(0.68f, 1.00f, lit),
                Mathf.Lerp(0.67f, 0.89f, lit),
                Mathf.Lerp(0.72f, 0.62f, lit),
                Mathf.Lerp(0.38f, 0.86f, lit)
            );

            float flutter = 0.28f + 0.72f * Mathf.Abs(Mathf.Sin(_timeSec * m.FlutterFreq + m.FlutterSeed));
            float s = m.SizeScale;

            if (lit > 0.45f)
            {
                canvas.DrawSetTransform(m.Pos, 0f, Vector2.One);
                canvas.DrawCircle(Vector2.Zero, 4.2f * s, new Color(1.0f, 0.84f, 0.50f, (lit - 0.45f) * 0.26f));
            }

            canvas.DrawSetTransform(m.Pos, m.Angle, new Vector2(s, s));
            float wingSpan = 3.9f * flutter;
            canvas.DrawCircle(new Vector2(-0.4f, -wingSpan * 0.62f), 2.1f * (0.55f + 0.45f * flutter), wingCol);
            canvas.DrawCircle(new Vector2(-0.4f,  wingSpan * 0.62f), 2.1f * (0.55f + 0.45f * flutter), wingCol);
            canvas.DrawLine(new Vector2(-2.2f, 0f), new Vector2(2.2f, 0f),
                new Color(0.95f, 0.86f, 0.68f, wingCol.A * 0.95f), 1.3f, true);
        }
        canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
    }
    #endregion

    #region Sunny Morning Autumn Birds & High-Altitude V-Flock Shadows
    private void UpdateBirds(float dt)
    {
        _birdCycleTime += dt;
        if (_birdStageIndex < BirdStageTriggerTimes.Length && _birdCycleTime >= BirdStageTriggerTimes[_birdStageIndex])
        {
            TriggerBirdStage(_birdStageIndex);
            _birdStageIndex++;
        }
        if (_birdCycleTime >= BirdCycleDuration)
        {
            _birdCycleTime -= BirdCycleDuration;
            _birdStageIndex = 0;
        }

        for (int i = 0; i < _birds.Length; i++)
        {
            if (!_birds[i].Active) continue;
            ref BirdAgent b = ref _birds[i];

            b.BankPhase += dt * (b.ShadowOnly ? 1.1f : 2.0f);
            b.GlideCycle += dt;

            bool gliding = b.GlideDuration > 0f && (b.GlideCycle % (1.15f + b.GlideDuration)) > 1.15f;
            if (gliding)
            {
                b.Frame = 0;
            }
            else
            {
                b.FlapTimer += dt * b.FlapSpeed;
                b.Frame = ((int)b.FlapTimer) % 6;
            }

            float speedBoost = gliding ? 1.08f : 1.0f;
            Vector2 perp = new Vector2(-Mathf.Sin(b.BaseAngle), Mathf.Cos(b.BaseAngle));
            float weave = b.ShadowOnly ? 5.0f : 14.0f;
            Vector2 instVel = b.Velocity * speedBoost + perp * (Mathf.Cos(b.BankPhase) * weave);

            b.Pos += instVel * dt;
            float rot = instVel.Angle();

            Vector2 shadowOffset = SunShadowDir * (118f * b.Altitude);
            Vector2 shadowPos = b.Pos + shadowOffset;

            if (!b.ShadowOnly)
            {
                b.Body.Visible = true;
                b.Body.Position = b.Pos;
                b.Body.Rotation = rot;
                b.Body.Scale = new Vector2(b.Scale, b.Scale);
                b.Body.Frame = b.Frame;
            }
            else
            {
                b.Body.Visible = false;
            }

            b.Shadow.Visible = true;
            b.Shadow.Position = shadowPos;
            b.Shadow.Rotation = rot;
            float shScale = b.Scale * (b.ShadowOnly ? 1.16f : 1.08f);
            b.Shadow.Scale = new Vector2(shScale, shScale * 0.92f);
            b.Shadow.Frame = b.Frame;
            float shadowAlpha = !b.ShadowOnly ? 0.38f : (b.Altitude > 1.3f ? 0.25f : 0.30f);
            b.Shadow.Modulate = new Color(1f, 1f, 1f, shadowAlpha);

            if (b.Pos.X < -340f || b.Pos.X > MapWidth + 340f ||
                b.Pos.Y < -380f || b.Pos.Y > MapHeight + 380f)
            {
                b.Active = false;
                b.Body.Visible = false;
                b.Shadow.Visible = false;
            }
        }
    }

    private void TriggerBirdStage(int stage)
    {
        switch (stage)
        {
            case 0:
                SpawnMidAltitudeShadowPair();
                break;
            case 1:
                SpawnVisibleSparrowTrajectory();
                break;
            case 2:
                SpawnHighMigratoryShadowFlock();
                break;
        }
    }

    private void SpawnMidAltitudeShadowPair()
    {
        float viewTop = GetViewTopY();
        Vector2 start = new Vector2(-120f, viewTop + 470f);
        float baseAngle = Mathf.DegToRad(14f);
        float speed = 176f;
        Vector2 forward = new Vector2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle));
        Vector2 side = new Vector2(-forward.Y, forward.X);

        for (int k = 0; k < 2; k++)
        {
            int slot = AllocateBirdSlot();
            if (slot < 0) break;

            Vector2 offset = k == 0 ? Vector2.Zero : (-forward * 74f + side * 56f);
            ref BirdAgent b = ref _birds[slot];
            b.Active = true;
            b.ShadowOnly = true;
            b.Pos = start + offset;
            b.BaseAngle = baseAngle;
            b.Velocity = forward * speed;
            b.Altitude = 1.15f;
            b.Scale = 0.84f - k * 0.04f;
            b.FlapTimer = k * 1.9f;
            b.FlapSpeed = 12.5f;
            b.GlideCycle = k * 0.5f;
            b.GlideDuration = 0.42f;
            b.BankPhase = k * 1.2f;
        }
    }

    private void SpawnVisibleSparrowTrajectory()
    {
        float viewTop = GetViewTopY();
        Vector2 start = new Vector2(-105f, viewTop + 1140f);
        float baseAngle = Mathf.DegToRad(-11f);
        float speed = 192f;
        Vector2 forward = new Vector2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle));
        Vector2 side = new Vector2(-forward.Y, forward.X);

        for (int k = 0; k < 2; k++)
        {
            int slot = AllocateBirdSlot();
            if (slot < 0) break;

            Vector2 offset = k == 0 ? Vector2.Zero : (-forward * 78f + side * 62f);
            ref BirdAgent b = ref _birds[slot];
            b.Active = true;
            b.ShadowOnly = false;
            b.Pos = start + offset;
            b.BaseAngle = baseAngle;
            b.Velocity = forward * speed;
            b.Altitude = 0.92f;
            b.Scale = 0.78f - k * 0.04f;
            b.FlapTimer = k * 2.1f;
            b.FlapSpeed = 14.8f;
            b.GlideCycle = k * 0.45f;
            b.GlideDuration = 0.40f;
            b.BankPhase = k * 1.4f;
        }
    }

    private void SpawnHighMigratoryShadowFlock()
    {
        float viewTop = GetViewTopY();
        const int count = 5;
        Vector2 leaderStart = new Vector2(210f, viewTop - 170f);
        float baseAngle = Mathf.DegToRad(58f);
        float speed = 128f;
        Vector2 forward = new Vector2(Mathf.Cos(baseAngle), Mathf.Sin(baseAngle));
        Vector2 side = new Vector2(-forward.Y, forward.X);

        for (int k = 0; k < count; k++)
        {
            int slot = AllocateBirdSlot();
            if (slot < 0) break;

            int rank = (k + 1) / 2;
            float wingSide = (k % 2 == 1) ? 1f : -1f;
            Vector2 vOffset = k == 0
                ? Vector2.Zero
                : (-forward * (rank * 58f) + side * (wingSide * rank * 48f));

            ref BirdAgent b = ref _birds[slot];
            b.Active = true;
            b.ShadowOnly = true;
            b.Pos = leaderStart + vOffset;
            b.BaseAngle = baseAngle;
            b.Velocity = forward * speed;
            b.Altitude = 1.45f;
            b.Scale = 0.96f;
            b.FlapTimer = k * 0.75f;
            b.FlapSpeed = 6.8f;
            b.GlideCycle = 0f;
            b.GlideDuration = 0f;
            b.BankPhase = k * 0.4f;
        }
    }

    private int AllocateBirdSlot()
    {
        for (int i = 0; i < _birds.Length; i++)
        {
            if (!_birds[i].Active) return i;
        }
        return -1;
    }
    #endregion

    #region Autumn Leaves (Sunny Float / Rainy Steep Wet Fall / Night Half-Density) & Dust Motes
    private void UpdateLeaves(float dt)
    {
        _leafSpawnCooldown -= dt;
        if (_leafSpawnCooldown <= 0f)
        {
            if (_isNight)
            {
                if (CountActiveLeaves() < MaxNightLeaves)
                    SpawnNightPeripheralLeaf(prewarmInsideView: false);
                _leafSpawnCooldown = _rng.RandfRange(1.85f, 2.95f);
            }
            else if (_isRainyDay)
            {
                if (CountActiveLeaves() < MaxRainLeaves)
                    SpawnRainWetLeaf(prewarmInsideView: false);
                _leafSpawnCooldown = _rng.RandfRange(1.45f, 2.35f);
            }
            else
            {
                SpawnMorningLeaf(prewarmInsideView: false);
                float gustFactor = Mathf.Clamp((_gustStrength - 0.8f) / 0.7f, 0f, 1f);
                _leafSpawnCooldown = Mathf.Lerp(1.65f, 0.72f, gustFactor) * _rng.RandfRange(0.75f, 1.25f);
            }
        }

        for (int i = 0; i < _leaves.Length; i++)
        {
            if (!_leaves[i].Active) continue;
            ref LeafParticle l = ref _leaves[i];

            if (_isRainyDay)
            {
                // Rain-soaked leaves: heavier, steeper downward drop, damped side slip, no upward float!
                l.SwayPhase += dt * 2.35f;
                l.TumblePhase += dt * l.TumbleSpeed * 0.72f;
                l.Angle += dt * l.SpinSpeed * 0.65f;

                Vector2 rainSway = new Vector2(
                    Mathf.Sin(l.SwayPhase) * 10.5f,
                    Mathf.Abs(Mathf.Sin(l.SwayPhase * 1.3f)) * 16.0f // Downward raindrop-battered pulses only
                );
                Vector2 vel = new Vector2(l.BaseVel.X * _gustStrength, l.BaseVel.Y);
                l.Pos += (vel + rainSway) * dt;
            }
            else
            {
                l.SwayPhase += dt * (_isNight ? 1.45f : 1.9f);
                l.TumblePhase += dt * l.TumbleSpeed * (0.75f + 0.4f * _gustStrength);
                l.Angle += dt * l.SpinSpeed * (0.7f + 0.5f * _gustStrength);

                Vector2 sway = new Vector2(
                    Mathf.Sin(l.SwayPhase) * (_isNight ? 16f : 22f),
                    Mathf.Cos(l.SwayPhase * 0.8f) * (_isNight ? 10f : 14f)
                );
                l.Pos += (l.BaseVel * _gustStrength + sway) * dt;
            }

            if (l.Pos.X > MapWidth + 90f || l.Pos.Y > MapHeight + 100f)
                l.Active = false;
        }
    }

    private int CountActiveLeaves()
    {
        int c = 0;
        for (int i = 0; i < _leaves.Length; i++)
            if (_leaves[i].Active) c++;
        return c;
    }

    private int FindFreeLeafSlot()
    {
        for (int i = 0; i < _leaves.Length; i++)
            if (!_leaves[i].Active) return i;
        return -1;
    }

    private void SpawnMorningLeaf(bool prewarmInsideView)
    {
        int slot = FindFreeLeafSlot();
        if (slot < 0) return;

        float viewTop = GetViewTopY();
        Vector2 startPos;
        if (prewarmInsideView)
            startPos = new Vector2(_rng.RandfRange(90f, 960f), viewTop + _rng.RandfRange(200f, 1720f));
        else if (_rng.Randf() < 0.65f)
            startPos = new Vector2(-45f, viewTop + _rng.RandfRange(-80f, 1550f));
        else
            startPos = new Vector2(_rng.RandfRange(20f, 780f), viewTop - 45f);

        _leaves[slot] = new LeafParticle
        {
            Active = true,
            Pos = startPos,
            BaseVel = new Vector2(_rng.RandfRange(54f, 86f), _rng.RandfRange(36f, 62f)),
            Variant = _rng.RandiRange(0, 3),
            Scale = _rng.RandfRange(0.84f, 1.15f),
            Angle = _rng.RandfRange(0f, Mathf.Tau),
            SpinSpeed = _rng.RandfRange(-1.8f, 1.8f),
            TumblePhase = _rng.RandfRange(0f, Mathf.Tau),
            TumbleSpeed = _rng.RandfRange(2.4f, 4.2f),
            SwayPhase = _rng.RandfRange(0f, Mathf.Tau),
            HeightOffset = _rng.RandfRange(22f, 46f),
            Alpha = _rng.RandfRange(0.84f, 0.96f)
        };
    }

    private void SpawnRainWetLeaf(bool prewarmInsideView)
    {
        // Rain-weighted leaves enter mostly from above and fall steeply (~65-72 deg downward) along the rain slant
        int slot = FindFreeLeafSlot();
        if (slot < 0) return;

        float viewTop = GetViewTopY();
        Vector2 startPos;
        if (prewarmInsideView)
            startPos = new Vector2(_rng.RandfRange(70f, 980f), viewTop + _rng.RandfRange(120f, 1680f));
        else if (_rng.Randf() < 0.72f)
            startPos = new Vector2(_rng.RandfRange(-30f, 920f), viewTop - 45f);
        else
            startPos = new Vector2(-40f, viewTop + _rng.RandfRange(0f, 1150f));

        _leaves[slot] = new LeafParticle
        {
            Active = true,
            Pos = startPos,
            BaseVel = new Vector2(_rng.RandfRange(34f, 54f), _rng.RandfRange(104f, 146f)),
            Variant = _rng.RandiRange(0, 3),
            Scale = _rng.RandfRange(0.80f, 1.08f),
            Angle = _rng.RandfRange(0.3f, 1.2f),
            SpinSpeed = _rng.RandfRange(-1.1f, 1.1f),
            TumblePhase = _rng.RandfRange(0f, Mathf.Tau),
            TumbleSpeed = _rng.RandfRange(1.7f, 2.8f),
            SwayPhase = _rng.RandfRange(0f, Mathf.Tau),
            HeightOffset = _rng.RandfRange(11f, 22f),
            Alpha = _rng.RandfRange(0.78f, 0.92f)
        };
    }

    private void SpawnNightPeripheralLeaf(bool prewarmInsideView)
    {
        int slot = FindFreeLeafSlot();
        if (slot < 0) return;

        float viewTop = GetViewTopY();
        Vector2 startPos;
        Vector2 baseVel;

        int band = _rng.RandiRange(0, 2);
        if (prewarmInsideView)
        {
            startPos = (_rng.Randf() < 0.5f)
                ? new Vector2(_rng.RandfRange(35f, 360f), viewTop + _rng.RandfRange(200f, 1660f))
                : new Vector2(_rng.RandfRange(680f, 1020f), viewTop + _rng.RandfRange(180f, 1560f));
            baseVel = new Vector2(_rng.RandfRange(32f, 52f), _rng.RandfRange(28f, 46f));
        }
        else if (band == 0)
        {
            startPos = new Vector2(-35f, viewTop + _rng.RandfRange(40f, 1480f));
            baseVel = new Vector2(_rng.RandfRange(34f, 56f), _rng.RandfRange(32f, 50f));
        }
        else if (band == 1)
        {
            startPos = new Vector2(_rng.RandfRange(540f, 960f), viewTop - 35f);
            baseVel = new Vector2(_rng.RandfRange(22f, 40f), _rng.RandfRange(36f, 54f));
        }
        else
        {
            startPos = new Vector2(_rng.RandfRange(20f, 420f), viewTop - 35f);
            baseVel = new Vector2(_rng.RandfRange(36f, 58f), _rng.RandfRange(34f, 50f));
        }

        _leaves[slot] = new LeafParticle
        {
            Active = true,
            Pos = startPos,
            BaseVel = baseVel,
            Variant = _rng.RandiRange(0, 3),
            Scale = _rng.RandfRange(0.76f, 1.02f),
            Angle = _rng.RandfRange(0f, Mathf.Tau),
            SpinSpeed = _rng.RandfRange(-1.3f, 1.3f),
            TumblePhase = _rng.RandfRange(0f, Mathf.Tau),
            TumbleSpeed = _rng.RandfRange(1.8f, 3.1f),
            SwayPhase = _rng.RandfRange(0f, Mathf.Tau),
            HeightOffset = _rng.RandfRange(16f, 32f),
            Alpha = _rng.RandfRange(0.68f, 0.84f)
        };
    }

    private void UpdateDustMotes(float dt)
    {
        for (int i = 0; i < _motes.Length; i++)
        {
            ref DustMote m = ref _motes[i];
            m.Phase += dt * m.Speed;
            m.Pos += new Vector2(
                (7.5f * _gustStrength + Mathf.Sin(m.Phase) * 6f) * dt,
                (3.2f + Mathf.Cos(m.Phase * 0.85f) * 5f) * dt
            );
            if (m.Pos.X > 990f) m.Pos.X = 105f;
            if (m.Pos.Y > 1840f) m.Pos.Y = 230f;
        }
    }
    #endregion

    #region Sunny Morning Warehouse Chimney Vapor & Guitar / Radio Details
    private void UpdateVaporWisps(float dt)
    {
        _vaporSpawnCooldown -= dt;
        if (_vaporSpawnCooldown <= 0f)
        {
            SpawnVaporWisp(0f);
            _vaporSpawnCooldown = _rng.RandfRange(0.95f, 1.55f);
        }

        for (int i = 0; i < _vapors.Length; i++)
        {
            if (!_vapors[i].Active) continue;
            ref VaporWisp v = ref _vapors[i];
            v.Age += dt;
            if (v.Age >= v.Lifetime)
            {
                v.Active = false;
                continue;
            }
            float t = v.Age / v.Lifetime;
            Vector2 drift = new Vector2(
                Mathf.Lerp(6f, 24f * _gustStrength, t) + Mathf.Sin(_timeSec * 1.8f + v.DriftSeed) * 5f,
                Mathf.Lerp(-16f, -5f, t)
            );
            v.Pos += drift * dt;
        }
    }

    private void SpawnVaporWisp(float initialAge)
    {
        for (int i = 0; i < _vapors.Length; i++)
        {
            if (_vapors[i].Active) continue;
            _vapors[i] = new VaporWisp
            {
                Active = true,
                Pos = ChimneyRimPos + new Vector2(_rng.RandfRange(-4f, 4f), _rng.RandfRange(-2f, 2f)),
                Age = initialAge,
                Lifetime = _rng.RandfRange(2.8f, 3.9f),
                StartRadius = _rng.RandfRange(4.5f, 6.5f),
                EndRadius = _rng.RandfRange(16f, 23f),
                DriftSeed = _rng.RandfRange(0f, Mathf.Tau)
            };
            break;
        }
    }

    private void UpdateMusicNotes(float dt)
    {
        bool guitarPlaying = (_morningGuitarAudio?.Playing == true) || (_heroGuitar?.Visible == true);
        if (guitarPlaying)
        {
            _noteSpawnCooldown -= dt;
            if (_noteSpawnCooldown <= 0f)
            {
                SpawnMusicNote();
                _noteSpawnCooldown = _rng.RandfRange(1.25f, 2.15f);
            }
        }

        for (int i = 0; i < _notes.Length; i++)
        {
            if (!_notes[i].Active) continue;
            ref MusicNote n = ref _notes[i];
            n.Age += dt;
            if (n.Age >= n.Lifetime)
            {
                n.Active = false;
                continue;
            }
            n.Pos += new Vector2(
                8f * _gustStrength + Mathf.Sin(n.Age * 2.4f + n.SwaySeed) * 11f,
                -22f
            ) * dt;
        }
    }

    private void SpawnMusicNote()
    {
        for (int i = 0; i < _notes.Length; i++)
        {
            if (_notes[i].Active) continue;
            _notes[i] = new MusicNote
            {
                Active = true,
                Pos = GuitarNoteOrigin + new Vector2(_rng.RandfRange(-12f, 14f), _rng.RandfRange(-6f, 4f)),
                Age = 0f,
                Lifetime = _rng.RandfRange(2.3f, 3.1f),
                SwaySeed = _rng.RandfRange(0f, Mathf.Tau),
                DoubleBeam = _rng.Randf() < 0.42f,
                Scale = _rng.RandfRange(0.88f, 1.12f)
            };
            break;
        }
    }
    #endregion

    #region Custom _Draw Renderers
    private void DrawSurfaceEffects(Node2D canvas)
    {
        if (_isNight)
        {
            if (_isRainyDay) DrawRainSplashes(canvas);
            DrawNightLampMoths(canvas);
            return;
        }

        if (_isRainyDay)
        {
            DrawRainSplashes(canvas);
        }
        else
        {
            // Sunny morning: Warehouse cylindrical metal roof vent rotating sunlight glints & vapor
            float spinSpeed = 2.6f * (0.75f + 0.45f * _gustStrength);
            for (int blade = 0; blade < 3; blade++)
            {
                float angle = (_timeSec * spinSpeed + blade * (Mathf.Tau / 3f)) % Mathf.Tau;
                float facing = Mathf.Sin(angle);
                if (facing <= 0.05f) continue;

                float xOffset = -Mathf.Cos(angle) * 12.5f;
                float specular = facing * Mathf.Clamp(1.0f - Mathf.Abs(xOffset + 3.5f) / 15f, 0.15f, 1f);
                float alpha = 0.34f * specular;

                Vector2 top = ChimneyCapCenter + new Vector2(xOffset, -8.0f);
                Vector2 bot = ChimneyCapCenter + new Vector2(xOffset,  8.0f);
                canvas.DrawLine(top, bot, new Color(1.0f, 0.98f, 0.90f, alpha), 2.4f, true);
            }

            for (int i = 0; i < _vapors.Length; i++)
            {
                if (!_vapors[i].Active) continue;
                ref VaporWisp v = ref _vapors[i];
                float t = v.Age / v.Lifetime;
                float r = Mathf.Lerp(v.StartRadius, v.EndRadius, t);
                float fade = Mathf.Sin(t * Mathf.Pi);
                float alpha = 0.11f * fade;
                canvas.DrawCircle(v.Pos, r, new Color(0.95f, 0.96f, 0.98f, alpha));
                canvas.DrawCircle(v.Pos + new Vector2(r * 0.22f, -r * 0.12f), r * 0.65f, new Color(1f, 1f, 1f, alpha * 0.7f));
            }
        }

        // Daytime radio standby LED + dial backlight + gentle signal ripple
        float breath = 0.5f + 0.5f * Mathf.Sin(_timeSec * 2.1f);
        canvas.DrawRect(
            new Rect2(RadioDialCenter - new Vector2(11.5f, 3.5f), new Vector2(23f, 7f)),
            new Color(1.0f, 0.78f, 0.38f, 0.10f + 0.10f * breath),
            true
        );
        canvas.DrawCircle(RadioLedPos, 3.4f, new Color(0.98f, 0.72f, 0.28f, 0.16f + 0.18f * breath));
        canvas.DrawCircle(RadioLedPos, 1.5f, new Color(1.0f, 0.90f, 0.55f, 0.55f + 0.35f * breath));

        float waveCycle = (_timeSec % 4.5f) / 2.2f;
        if (waveCycle < 1.0f)
        {
            float waveRadius = Mathf.Lerp(7f, 26f, waveCycle);
            float waveAlpha = (1.0f - waveCycle) * 0.20f;
            canvas.DrawArc(RadioWaveOrigin, waveRadius, Mathf.DegToRad(-135f), Mathf.DegToRad(-45f),
                14, new Color(1.0f, 0.88f, 0.60f, waveAlpha), 1.4f, true);
        }
    }

    private void DrawAirEffects(Node2D canvas)
    {
        if (!_isNight && !_isRainyDay)
        {
            // Sunny morning golden floating dust motes
            for (int i = 0; i < _motes.Length; i++)
            {
                ref DustMote m = ref _motes[i];
                float twinkle = 0.55f + 0.45f * Mathf.Sin(m.Phase * 1.7f);
                float a = m.BaseAlpha * twinkle;
                canvas.DrawCircle(m.Pos, m.Radius * 1.8f, new Color(1.0f, 0.92f, 0.68f, a * 0.35f));
                canvas.DrawCircle(m.Pos, m.Radius * 0.85f, new Color(1.0f, 0.97f, 0.84f, a));
            }
        }

        if (_isRainyDay)
        {
            // Mid-ground rain streaks integrated into the rooftop airspace
            DrawRainStreaks(canvas, foreground: false);
        }

        // Tumbling autumn leaves (warm golden in sun; damp cool-toned steep drop in rain; moonlit at night)
        if (_leafAtlas != null)
        {
            Rect2 dstRect = new Rect2(-16f, -16f, 32f, 32f);
            for (int i = 0; i < _leaves.Length; i++)
            {
                if (!_leaves[i].Active) continue;
                ref LeafParticle l = ref _leaves[i];
                Rect2 srcRect = new Rect2(l.Variant * 32f, 0f, 32f, 32f);
                float tumbleY = Mathf.Clamp(Mathf.Cos(l.TumblePhase), -1f, 1f);
                float absFlip = Mathf.Max(0.24f, Mathf.Abs(tumbleY));

                Vector2 shPos = l.Pos + (_isRainyDay ? new Vector2(0.32f, 0.92f) : SunShadowDir) * l.HeightOffset;
                float shAlpha = (_isNight ? 0.11f : (_isRainyDay ? 0.13f : 0.22f)) * l.Alpha;
                canvas.DrawSetTransform(shPos, l.Angle, new Vector2(l.Scale * 0.95f, l.Scale * absFlip * 0.85f));
                canvas.DrawTextureRectRegion(_leafAtlas, dstRect, srcRect, new Color(0.05f, 0.07f, 0.13f, shAlpha));

                canvas.DrawSetTransform(l.Pos, l.Angle, new Vector2(l.Scale, l.Scale * absFlip));
                float shade = 0.88f + 0.16f * Mathf.Max(0f, tumbleY);
                Color leafCol;
                if (_isNight)
                {
                    float whWarm = 1.0f - SmoothStep(40f, 150f, l.Pos.DistanceTo(WarehouseLampPos));
                    float drWarm = 1.0f - SmoothStep(35f, 130f, l.Pos.DistanceTo(DoorLampPos));
                    float lampWarm = Mathf.Max(whWarm, drWarm);
                    Vector3 nightTint = new Vector3(0.45f, 0.54f, 0.74f).Lerp(new Vector3(0.95f, 0.84f, 0.66f), lampWarm * 0.7f);
                    leafCol = new Color(nightTint.X * shade, nightTint.Y * shade, nightTint.Z * shade, l.Alpha);
                }
                else if (_isRainyDay)
                {
                    // Damp darkened wet autumn leaf color under overcast rainy sky
                    leafCol = new Color(0.76f * shade, 0.79f * shade, 0.86f * shade, l.Alpha);
                }
                else
                {
                    leafCol = new Color(shade, shade, shade, l.Alpha);
                }
                canvas.DrawTextureRectRegion(_leafAtlas, dstRect, srcRect, leafCol);
            }
            canvas.DrawSetTransform(Vector2.Zero, 0f, Vector2.One);
        }

        if (!_isNight)
        {
            for (int i = 0; i < _notes.Length; i++)
            {
                if (!_notes[i].Active) continue;
                ref MusicNote n = ref _notes[i];
                float t = n.Age / n.Lifetime;
                float fade = Mathf.Sin(Mathf.Min(1f, t * 3.5f) * Mathf.Pi * 0.5f) * (1.0f - SmoothStep(0.55f, 1.0f, t));
                Color col = new Color(1.0f, 0.91f, 0.64f, 0.68f * fade);
                DrawVectorMusicNote(canvas, n.Pos, n.Scale, n.DoubleBeam, col);
            }
        }
    }

    private static void DrawVectorMusicNote(Node2D canvas, Vector2 pos, float s, bool doubleNote, Color col)
    {
        if (!doubleNote)
        {
            Vector2 head = pos;
            Vector2 top = pos + new Vector2(3.2f * s, -14.5f * s);
            canvas.DrawCircle(head, 3.6f * s, col);
            canvas.DrawLine(head + new Vector2(3.0f * s, -0.5f * s), top, col, 1.8f * s, true);
            canvas.DrawLine(top, top + new Vector2(5.5f * s, 4.2f * s), col, 1.7f * s, true);
        }
        else
        {
            Vector2 h1 = pos + new Vector2(-4.5f * s, 1.5f * s);
            Vector2 h2 = pos + new Vector2( 5.5f * s, -1.0f * s);
            Vector2 t1 = h1 + new Vector2(2.8f * s, -13.5f * s);
            Vector2 t2 = h2 + new Vector2(2.8f * s, -13.5f * s);
            canvas.DrawCircle(h1, 3.3f * s, col);
            canvas.DrawCircle(h2, 3.3f * s, col);
            canvas.DrawLine(h1 + new Vector2(2.7f * s, 0f), t1, col, 1.7f * s, true);
            canvas.DrawLine(h2 + new Vector2(2.7f * s, 0f), t2, col, 1.7f * s, true);
            canvas.DrawLine(t1, t2, col, 2.3f * s, true);
        }
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp((x - edge0) / (edge1 - edge0), 0f, 1f);
        return t * t * (3f - 2f * t);
    }
    #endregion
}
