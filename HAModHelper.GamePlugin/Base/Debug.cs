using HAModHelper.GamePlugin.Items.Systems;
using HAModHelper.GamePlugin.Perks.Systems;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;

namespace HAModHelper.GamePlugin.Debug;

public sealed class DebugHelper
{
    public UIBase? DebugUIBase { get; private set; }
    public DebugPanel? DebugUIPanel { get; private set; }
    public static DebugHelper Instance { get; } = new();
    public void Initialize()
    {
        ItemManager.Instance.AddItem(new Item
        {
            ModId = "hamltest",
            ItemId = "minosprime",
            Name = "Minos Prime",
            Description = "debug test item",
            SpritePath = "item egg",
            StackLimit = 10,
        });

        PerkManager.Instance.AddPerk(new Perk
        {
            ModId = "hamltest",
            PerkId = "sisyphyusprime",
            Name = "Sisyphus Prime",
            Description = "Die.",
            DetailedDescription = "Kills everything around you (when I code it)",
            SpritePath = "item egg",
        });
    }

    public void InitializeUI()
    {
        DebugUIBase = UniversalUI.RegisterUI("com.erisws.hamodhelper", OnDebugUIUpdate);
        DebugUIPanel = new(DebugUIBase);
    }

    public void OnDebugUIUpdate()
    {
        
    }

    public class DebugPanel : UniverseLib.UI.Panels.PanelBase
    {
        public DebugPanel(UIBase owner) : base(owner) { }

        public override string Name => "HAModHelper Debug";
        public override int MinWidth => 100;
        public override int MinHeight => 200;
        // In UniverseLib panels the anchors only set the SIZE (here: 25% x 25% of
        // the screen); the position comes from DefaultPosition, which is where the
        // panel's top-left corner goes, relative to the screen CENTER.
        public override Vector2 DefaultAnchorMin => new(0f, 0f);
        public override Vector2 DefaultAnchorMax => new(0.25f, 0.25f);
        public override Vector2 DefaultPosition
        {
            get
            {
                Vector2 screen = Owner.Panels.ScreenDimensions;
                return new Vector2(-screen.x / 2f + 10f, screen.y / 2f - 10f);
            }
        }
        public override bool CanDragAndResize => true;

        protected override void ConstructPanelContent()
        {
            Text myText = UIFactory.CreateLabel(ContentRoot, "myText", "Hello! This will do something next build.");
            UIFactory.SetLayoutElement(myText.gameObject, minWidth: 200, minHeight: 25);
        }
    }
}