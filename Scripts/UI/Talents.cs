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
            Background.ThemeTypeVariation = $"PropertyRarity{Mathf.Clamp(talent.Rarity, 1, 4)}";
        }

        private void OpenDetails()
        {
            if (!Visible || UIManager.Instance == null) return;
            var details = (DetailsTalent)UIManager.Instance.ShowUI("res://UI/DetailsTag/DetailsTalent.tscn");
            details.InitialTips(TalentID);
        }
    }
}
