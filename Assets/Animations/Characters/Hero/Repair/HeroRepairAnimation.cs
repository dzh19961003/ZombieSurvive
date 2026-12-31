using Godot;

public partial class HeroRepairAnimation : Node2D
{
    private const float Swings = 3.0f;
    private const float UpperArmLength = 24.0f;
    private const float ForearmLength = 23.0f;
    private const float HammerScale = 0.225f;
    private const float ImpactPhase = 0.49f;
    private static readonly Vector2 Shoulder = new(-1, -105);
    private static readonly Vector2 GripToHammerHead = new(100, -139);
    private static readonly Pose Rest = new(Mathf.DegToRad(119), Mathf.DegToRad(184), -2.68f);
    private static readonly Pose Windup = new(Mathf.DegToRad(142), Mathf.DegToRad(228), -1.66f);
    private static readonly Pose Impact = new(Mathf.DegToRad(109), Mathf.DegToRad(165), 2.97f);
    private static readonly Pose Recoil = new(Mathf.DegToRad(119), Mathf.DegToRad(195), -2.92f);
    private static readonly Pose BenchImpact = new(Mathf.DegToRad(134), Mathf.DegToRad(189), 3.19f);
    internal bool AtWorkbench { get; set; }
    private Vector2 _hitPoint;
    private static readonly Vector2[] SparkDirections =
    {
        new(-22, -9), new(-12, -21), new(3, -20), new(-19, 5),
    };

    private readonly record struct Pose(float UpperAngle, float ForearmAngle, float HammerAngle)
    {
        public Vector2 Elbow => Shoulder + Vector2.FromAngle(UpperAngle) * UpperArmLength;
        public Vector2 Wrist => Elbow + Vector2.FromAngle(ForearmAngle) * ForearmLength;
    }

    private Polygon2D _sleeveOutline;
    private Polygon2D _sleeveFabric;
    private Polygon2D _sleeveLight;
    private Polygon2D _cuff;
    private Node2D _grip;
    private float _impactAge = -1;

    public override void _Ready()
    {
        _sleeveOutline = GetNode<Polygon2D>("Sleeve/Outline");
        _sleeveFabric = GetNode<Polygon2D>("Sleeve/Fabric");
        _sleeveLight = GetNode<Polygon2D>("Sleeve/Light");
        _cuff = GetNode<Polygon2D>("Sleeve/Cuff");
        _grip = GetNode<Node2D>("Grip");
        SetProgress(0);
    }

    internal void SetProgress(float progress)
    {
        float phase = Mathf.PosMod(progress * Swings, 1.0f);
        var impact = AtWorkbench ? BenchImpact : Impact;
        _hitPoint = impact.Wrist + Vector2.FromAngle(impact.HammerAngle) * GripToHammerHead.Length() * HammerScale;
        Pose pose = phase switch
        {
            < 0.31f => Blend(Rest, Windup, Mathf.SmoothStep(0, 1, phase / 0.31f)),
            < ImpactPhase => Blend(Windup, impact, Mathf.Pow((phase - 0.31f) / (ImpactPhase - 0.31f), 2)),
            < 0.64f => Blend(impact, Recoil, Mathf.SmoothStep(0, 1, (phase - ImpactPhase) / (0.64f - ImpactPhase))),
            _ => Blend(Recoil, Rest, Mathf.SmoothStep(0, 1, (phase - 0.64f) / 0.36f)),
        };

        DrawSleeve(pose);
        _grip.Position = pose.Wrist;
        _grip.Rotation = pose.HammerAngle - GripToHammerHead.Angle();
        _impactAge = (phase - ImpactPhase) / 0.18f;
        QueueRedraw();
    }

    internal void EquipShovel(Texture2D shovel)
    {
        var tool = _grip.GetNode<Sprite2D>("Hammer");
        tool.Texture = shovel;
        tool.Offset = new Vector2(-68, -25);
        tool.Scale = Vector2.One * .82f;
    }

    internal void Dig(float progress, float dig)
    {
        // 两次破土与作物的摇晃同步，果实弹出时把铲子收回身边。
        float rest = Mathf.SmoothStep(.51f, .72f, progress);
        var pose = Blend(new Pose(2.44f, 3.68f, -.21f), new Pose(2.23f, 3.17f, .28f), dig);
        pose = Blend(pose, new Pose(1.74f, 2.35f, -.55f), rest);
        DrawSleeve(pose);
        _grip.Position = pose.Wrist;
        _grip.Rotation = pose.HammerAngle;
    }

    private static Pose Blend(Pose from, Pose to, float weight) => new(
        Mathf.LerpAngle(from.UpperAngle, to.UpperAngle, weight),
        Mathf.LerpAngle(from.ForearmAngle, to.ForearmAngle, weight),
        Mathf.LerpAngle(from.HammerAngle, to.HammerAngle, weight));

    private void DrawSleeve(Pose pose)
    {
        Vector2 upper = Vector2.FromAngle(pose.UpperAngle);
        Vector2 forearm = Vector2.FromAngle(pose.ForearmAngle);
        Vector2 upperNormal = upper.Orthogonal();
        Vector2 forearmNormal = forearm.Orthogonal();
        Vector2 elbowNormal = (upperNormal + forearmNormal).Normalized();
        Vector2 shoulderEdge = Shoulder - upper * 5.0f;
        Vector2 elbow = pose.Elbow;
        Vector2 wrist = pose.Wrist;
        Vector2 cuffLength = forearm * 5.0f;
        Vector2 nearShoulder = (shoulderEdge - upperNormal * 8.5f).Round();
        Vector2 farShoulder = (shoulderEdge + upperNormal * 8.5f).Round();
        Vector2 nearElbow = (elbow - elbowNormal * 8.0f).Round();
        Vector2 farElbow = (elbow + elbowNormal * 8.0f).Round();
        Vector2 nearCuff = (wrist - forearmNormal * 5.5f).Round();
        Vector2 farCuff = (wrist + forearmNormal * 5.5f).Round();

        // One sleeve silhouette follows both joints without stretching or separating at the elbow.
        _sleeveOutline.Polygon = [nearShoulder, nearElbow, nearCuff, farCuff, farElbow, farShoulder];
        _sleeveFabric.Polygon =
        [
            (nearShoulder + upperNormal * 2.5f).Round(), (nearElbow + elbowNormal * 2.0f).Round(),
            (nearCuff + forearmNormal * 2.0f - cuffLength * 0.2f).Round(),
            (farCuff - forearmNormal * 2.0f - cuffLength * 0.2f).Round(),
            (farElbow - elbowNormal * 2.0f).Round(), (farShoulder - upperNormal * 2.5f).Round(),
        ];
        _sleeveLight.Polygon =
        [
            (nearShoulder + upperNormal * 3.0f).Round(), (nearElbow + elbowNormal * 2.5f).Round(),
            (nearCuff + forearmNormal * 2.5f - cuffLength).Round(),
            (wrist - cuffLength - forearmNormal * 0.5f).Round(), (elbow + elbowNormal * 0.5f).Round(),
            (Shoulder - upperNormal * 2.0f).Round(),
        ];
        _cuff.Polygon = [(nearCuff - cuffLength * 0.72f).Round(), (farCuff - cuffLength * 0.72f).Round(), farCuff, nearCuff];
    }

    public override void _Draw()
    {
        if (_impactAge < 0 || _impactAge >= 1) return;

        var tint = new Color(1.0f, 0.75f, 0.38f, 1.0f - _impactAge);
        foreach (var direction in SparkDirections)
        {
            Vector2 tip = (_hitPoint + direction * (0.3f + _impactAge)).Round();
            Vector2 tail = (tip - direction.Normalized() * (5.0f - 3.0f * _impactAge)).Round();
            DrawLine(tail, tip, tint, 2.0f);
        }
    }
}
