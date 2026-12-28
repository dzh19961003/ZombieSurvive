using Godot;

namespace MyProject
{
    public partial class Talents : Control
    {
        private const int DefaultNameFontSize = 25;
        private const int MinNameFontSize = 17;

        private static readonly Texture2D[] RarityEmblems =
        {
            GD.Load<Texture2D>("res://Assets/Images/UI/Property/trait_emblem_1.png"),
            GD.Load<Texture2D>("res://Assets/Images/UI/Property/trait_emblem_2.png"),
            GD.Load<Texture2D>("res://Assets/Images/UI/Property/trait_emblem_3.png"),
            GD.Load<Texture2D>("res://Assets/Images/UI/Property/trait_emblem_4.png"),
        };

        private static readonly Color[] RarityTextColors =
        {
            Color.FromHtml("#e2f7e8"),
            Color.FromHtml("#e0f1ff"),
            Color.FromHtml("#efe4ff"),
            Color.FromHtml("#ffeed0"),
        };

        private static readonly Color[] RarityWellRims =
        {
            Color.FromHtml("#4e9270"),
            Color.FromHtml("#4e94c2"),
            Color.FromHtml("#9270c4"),
            Color.FromHtml("#cc8c3e"),
        };

        [Export] public Panel Background;
        [Export] public Button HitArea;
        [Export] public Label TalentName;

        public int TalentID { get; set; }

        public override void _Ready()
        {
            HitArea.Pressed += OpenDetails;
        }

        public void Setup(int id)
        {
            TalentID = id;
            InitialState();
        }

        public void InitialState()
        {
            if (ConfigManager.Instance == null || !ConfigManager.Instance.talentDic.TryGetValue(TalentID, out var talent))
            {
                Hide();
                return;
            }

            Show();
            int rarity = Mathf.Clamp(talent.Rarity, 1, 4);
            int idx = rarity - 1;

            TalentName.Text = talent.Name;
            FitTalentName(talent.Name);
            HitArea.TooltipText = talent.Name;
            Background.ThemeTypeVariation = $"PropertyRarity{rarity}";
            TalentName.AddThemeColorOverride("font_color", RarityTextColors[idx]);

            var well = GetNodeOrNull<Panel>("EmblemWell");
            if (well != null)
            {
                var rim = RarityWellRims[idx];
                rim.A = 0.48f;
                well.AddThemeStyleboxOverride("panel", new StyleBoxFlat
                {
                    BgColor = new Color(0.018f, 0.062f, 0.105f, 0.92f),
                    BorderColor = rim,
                    BorderWidthLeft = 1,
                    BorderWidthTop = 1,
                    BorderWidthRight = 1,
                    BorderWidthBottom = 1,
                    CornerRadiusTopLeft = 7,
                    CornerRadiusTopRight = 7,
                    CornerRadiusBottomLeft = 7,
                    CornerRadiusBottomRight = 7,
                });
                var emblem = well.GetNodeOrNull<TextureRect>("Emblem");
                if (emblem != null)
                    emblem.Texture = RarityEmblems[idx];
            }
        }

        private void FitTalentName(string text)
        {
            var font = TalentName.GetThemeFont("font");
            float cardWidth = Mathf.Max(CustomMinimumSize.X, Size.X);
            float availWidth = cardWidth - TalentName.OffsetLeft + TalentName.OffsetRight - 4f;
            int fontSize = DefaultNameFontSize;
            while (fontSize > MinNameFontSize && font.GetStringSize(text, fontSize: fontSize).X > availWidth)
                fontSize--;
            TalentName.AddThemeFontSizeOverride("font_size", fontSize);
        }

        private void OpenDetails()
        {
            if (!Visible || UIManager.Instance == null) return;
            var details = (DetailsTalent)UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsTalent.tscn");
            details.InitialTips(TalentID);
        details.EnableButtonFeedback();
        }
    }
}
