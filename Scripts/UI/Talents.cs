using Godot;

namespace MyProject
{
    public partial class Talents : Control
    {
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
            TalentName.Text = talent.Name;
            HitArea.TooltipText = talent.Name;
            int rarity = Mathf.Clamp(talent.Rarity, 1, 4);
            Background.ThemeTypeVariation = $"PropertyRarity{rarity}";
            Color textColor = rarity switch
            {
                1 => Color.FromHtml("#cbf5d8"),
                2 => Color.FromHtml("#cbe7ff"),
                3 => Color.FromHtml("#e6d4ff"),
                4 => Color.FromHtml("#ffe3ad"),
                _ => Colors.White
            };
            TalentName.AddThemeColorOverride("font_color", textColor);
        }

        private void OpenDetails()
        {
            if (!Visible || UIManager.Instance == null) return;
            var details = (DetailsTalent)UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsTalent.tscn");
            details.InitialTips(TalentID);
        }
    }
}
