using System.Text;
using HAModHelper.GamePlugin.Items.Systems;
using HAModHelper.GamePlugin.Networking.Systems;
using HAModHelper.GamePlugin.Perks.Systems;
using UnityEngine;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Models;

namespace HAModHelper.GamePlugin.Core.Debug;

#if DEBUG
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
        // Hidden until the gear button is tapped.
        DebugUIPanel.SetActive(false);

        ConstructGearButton();
    }

    void ConstructGearButton()
    {
        // Parented to the canvas root (not the panel) so it stays visible while
        // the panel is closed.
        ButtonRef gear = UIFactory.CreateButton(DebugUIBase!.RootObject, "ReopenDebugUI", "⚙");
        UIFactory.SetLayoutElement(gear.Component.gameObject, ignoreLayout: true);

        RectTransform rect = gear.Component.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f); // top-left of screen
        rect.anchoredPosition = new Vector2(5f, -5f);
        rect.sizeDelta = new Vector2(32f, 32f);

        gear.OnClick += () => DebugUIPanel!.SetActive(true);
    }

    public void OnDebugUIUpdate()
    {
        DebugUIPanel?.Tick();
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

        readonly Dictionary<string, GameObject> pages = new();
        GameObject mainPage = null!;

        protected override void ConstructPanelContent()
        {
            // Main page: the vertical list of tab buttons.
            mainPage = UIFactory.CreateVerticalGroup(ContentRoot, "MainPage",
                true, false, true, true, 3, new Vector4(2, 2, 2, 2));
            UIFactory.SetLayoutElement(mainPage, flexibleWidth: 9999, flexibleHeight: 9999);

            AddPage("Misc", page =>
            {
                GameObject row = UIFactory.CreateHorizontalGroup(page, "StackRow",
                    false, false, true, true, 3, new Vector4(2, 2, 2, 2));
                UIFactory.SetLayoutElement(row, minHeight: 28, flexibleWidth: 9999);

                Text label = UIFactory.CreateLabel(row, "lbl", "Set level to:");
                UIFactory.SetLayoutElement(label.gameObject, minWidth: 90, minHeight: 25, flexibleWidth: 0);

                InputFieldRef input = UIFactory.CreateInputField(row, "LVLInput", "69420");
                UIFactory.SetLayoutElement(input.GameObject, minHeight: 25, flexibleWidth: 9999);

                ButtonRef setBtn = UIFactory.CreateButton(row, "SetBtn", "Set");
                UIFactory.SetLayoutElement(setBtn.Component.gameObject, minWidth: 50, minHeight: 25, flexibleWidth: 0);

                setBtn.OnClick += () =>
                {
                    if (int.TryParse(input.Text, out int value))
                        HAMHLog.Info($"[HAMH-DBG] Atempting to set level to {value}");
                    else
                        input.Text = "";   // reject garbage
                };

                var gemsRow = UIFactory.CreateHorizontalGroup(page, "GemsRow",
                    false, false, true, true, 3, new Vector4(2, 2, 2, 2));
                UIFactory.SetLayoutElement(gemsRow, minHeight: 28, flexibleWidth: 9999);
                var gems = UIFactory.CreateInputField(gemsRow, "GemsInput", "0-32767");
                UIFactory.SetLayoutElement(gems.GameObject, minHeight: 25, flexibleWidth: 9999);
                gems.Text = "30000";
                var setGems = UIFactory.CreateButton(gemsRow, "SetGems", "Set gems");
                UIFactory.SetLayoutElement(setGems.Component.gameObject, minWidth: 90, minHeight: 25);
                setGems.OnClick += () =>
                {
                    var data = PlayerData.Instance;
                    if (data == null) return;
                    if (!short.TryParse(gems.Text, out var value) || value < 0)
                    {
                        gems.Text = data.GetGlobalShort("GEMS").ToString();
                        return;
                    }
                    data.SetGlobalShort("GEMS", value);
                    var shop = ShopControl.Instance;
                    if (shop != null && shop.text_GEM_count != null) shop.BlobbleGemText();
                };

                // Restores the game's own dev interface. See DevMode for why
                // this is one field and not a UI rebuild.
                ButtonRef devBtn = UIFactory.CreateButton(page, "DevModeBtn", "Dev UI: OFF");
                UIFactory.SetLayoutElement(devBtn.Component.gameObject, minHeight: 28, flexibleWidth: 9999);

                devBtn.OnClick += () =>
                {
                    DevMode.Toggle();
                    devBtn.ButtonText.text = $"Dev UI: {(DevMode.Enabled ? "ON" : "OFF")}";
                };

                // The game's own console, shipped intact. See DevConsole.
                ButtonRef consoleBtn = UIFactory.CreateButton(page, "ConsoleBtn", "Toggle game console");
                UIFactory.SetLayoutElement(consoleBtn.Component.gameObject, minHeight: 28, flexibleWidth: 9999);
                consoleBtn.OnClick += DevConsole.Toggle;
            });

            AddPage("Items", page =>
            {
                GameObject row = UIFactory.CreateHorizontalGroup(page, "StackRow",
                    false, false, true, true, 3, new Vector4(2, 2, 2, 2));
                UIFactory.SetLayoutElement(row, minHeight: 28, flexibleWidth: 9999);

                Text label = UIFactory.CreateLabel(row, "lbl", "Give Item:");
                UIFactory.SetLayoutElement(label.gameObject, minWidth: 90, minHeight: 25, flexibleWidth: 0);

                InputFieldRef input = UIFactory.CreateInputField(row, "ItemInput", "hamltest:minosprime");
                UIFactory.SetLayoutElement(input.GameObject, minHeight: 25, flexibleWidth: 9999);

                ButtonRef giveBtn = UIFactory.CreateButton(row, "GiveBtn", "Give");
                UIFactory.SetLayoutElement(giveBtn.Component.gameObject, minWidth: 50, minHeight: 25, flexibleWidth: 0);

                giveBtn.OnClick += () =>
                {
                    HAMHLog.Info($"[HAMH-DBG] Atempting to give item {input.Text}");
                    var ictr = UnityEngine.Object.FindObjectOfType<inventory_ctr>();
                    if (ictr != null)
                    {
                        ictr.GiveItem(input.Text, 1, null);
                    }
                    else
                    {
                        HAMHLog.Info($"[HAMH-DBG] inventory_ctr isn't ready yet :(");
                    }
                };
            });

            AddPage("Perks", page =>
            {
                UIFactory.CreateLabel(page, "lbl", "perk debug stuff goes here");
            });

            AddPage("Online", page =>
            {
                GameObject scroll = UIFactory.CreateScrollView(page, "OnlineInfoScroll",
                    out GameObject content, out _);
                UIFactory.SetLayoutElement(scroll, minHeight: 80, flexibleHeight: 9999, flexibleWidth: 9999);

                Text info = UIFactory.CreateLabel(content, "OnlineInfo", "...", TextAnchor.UpperLeft);
                UIFactory.SetLayoutElement(info.gameObject, minHeight: 25, flexibleWidth: 9999);

                var (friendIp, friendPort, _) = ServerControl.GetFriendServer();
                InputFieldRef friendInput = Row("Friend:", "FriendInput", $"{friendIp}:{friendPort}");

                GameObject friendBtns = UIFactory.CreateHorizontalGroup(page, "FriendBtns",
                    false, false, true, true, 3, new Vector4(2, 2, 2, 2));
                UIFactory.SetLayoutElement(friendBtns, minHeight: 28, flexibleWidth: 9999);

                Btn(friendBtns, "SetFriendBtn", "Set", () =>
                {
                    if (ServerControl.TryParseEndpoint(friendInput.Text, ServerControl.DefaultFriendPort,
                            out string ip, out int port))
                        ServerControl.SetFriendServer(ip, port);
                    else
                        HAMHLog.Info("[HAMH-DBG] Bad friend server address");
                });

                Btn(friendBtns, "ResetFriendBtn", "Default", () =>
                {
                    ServerControl.ResetFriendServer();
                    var (ip, port, _) = ServerControl.GetFriendServer();
                    friendInput.Text = $"{ip}:{port}";
                });

                Btn(friendBtns, "ReconnectFriendBtn", "Reconnect", () => ServerControl.ReconnectFriendServer());

                InputFieldRef gameInput = Row("Game:", "GameInput",
                    string.IsNullOrEmpty(ServerControl.GameServerIp)
                        ? $"1.2.3.4:{ServerControl.DefaultGamePort}"
                        : $"{ServerControl.GameServerIp}:{ServerControl.GameServerPort}");

                Btn(page, "JoinBtn", "Join game server", () =>
                {
                    if (ServerControl.TryParseEndpoint(gameInput.Text, ServerControl.DefaultGamePort,
                            out string ip, out int port))
                        ServerControl.JoinGameServer(ip, port);
                    else
                        HAMHLog.Info("[HAMH-DBG] Bad game server address");
                });

                // Tick drives this while the page is open.
                onlineRefresh = () => info.text = OnlineInfo();

                InputFieldRef Row(string label, string name, string value)
                {
                    GameObject row = UIFactory.CreateHorizontalGroup(page, $"{name}Row",
                        false, false, true, true, 3, new Vector4(2, 2, 2, 2));
                    UIFactory.SetLayoutElement(row, minHeight: 28, flexibleWidth: 9999);

                    Text lbl = UIFactory.CreateLabel(row, "lbl", label);
                    UIFactory.SetLayoutElement(lbl.gameObject, minWidth: 50, minHeight: 25, flexibleWidth: 0);

                    InputFieldRef field = UIFactory.CreateInputField(row, name, "ip:port");
                    UIFactory.SetLayoutElement(field.GameObject, minHeight: 25, flexibleWidth: 9999);
                    field.Text = value;
                    return field;
                }

                void Btn(GameObject parent, string name, string text, Action onClick)
                {
                    ButtonRef btn = UIFactory.CreateButton(parent, name, text);
                    UIFactory.SetLayoutElement(btn.Component.gameObject, minHeight: 25, flexibleWidth: 9999);
                    btn.OnClick += onClick;
                }

                string OnlineInfo()
                {
                    var net = NetworkManager.Instance;
                    var sb = new StringBuilder();

                    sb.AppendLine("<b>Game Server</b>");
                    sb.AppendLine($"status: {ServerControl.GameServerStatus}");
                    if (!string.IsNullOrEmpty(ServerControl.GameServerIp))
                        sb.AppendLine($"addr: {ServerControl.GameServerIp}:{ServerControl.GameServerPort}");

                    var gsc = GameServerConnector.Instance;
                    if (gsc != null)
                    {
                        sb.AppendLine($"name: {(string.IsNullOrEmpty(gsc.server_name) ? "-" : gsc.server_name)}");
                        sb.AppendLine($"logged in: {gsc.completely_logged_in} | host: {gsc.is_host} | mod: {gsc.is_moderator}");
                        sb.AppendLine($"pvp: {gsc.pvp_enabled} | others: {gsc.n_others_in_game}");
                        if (!string.IsNullOrEmpty(gsc.disconnected_string))
                            sb.AppendLine($"last dc: {gsc.disconnected_string}");
                    }

                    sb.AppendLine(net.IsHAMPServer
                        ? $"HAMP: {net.ServerIdent} (proto {net.ServerProtocol})\nchannels: {string.Join(", ", net.ServerChannels)}"
                        : "HAMP: no");

                    sb.AppendLine();
                    sb.AppendLine("<b>Friend Server</b>");
                    var (ip, port, custom) = ServerControl.GetFriendServer();
                    sb.AppendLine($"status: {ServerControl.FriendServerStatus}");
                    sb.AppendLine($"addr: {ip}:{port} ({(custom ? "custom" : "default")})");

                    var fsc = FriendServerConnector.Instance;
                    if (fsc != null)
                        sb.AppendLine($"logged in: {fsc.fully_logged_in}");

                    var fsr = FriendServerReceiver.Instance;
                    if (fsr != null)
                        sb.AppendLine($"friends: {(fsr.friends == null ? 0 : fsr.friends.Count)} " +
                                      $"({fsr.NumFriendsOnline()} online) | unread: {fsr.total_unread}");

                    sb.AppendLine(net.IsHampFriendServer ? $"HAMP: {net.FriendServerIdent}" : "HAMP: no");
                    return sb.ToString();
                }
            });

            onlinePage = pages["Online"];
        }

        GameObject? onlinePage;
        Action? onlineRefresh;
        float nextOnlineRefresh;

        internal void Tick()
        {
            if (onlineRefresh == null || onlinePage == null || !onlinePage.activeSelf) return;
            if (Time.unscaledTime < nextOnlineRefresh) return;
            nextOnlineRefresh = Time.unscaledTime + 0.5f;
            onlineRefresh();
        }

        void AddPage(string title, Action<GameObject> buildContent)
        {
            // The page container, hidden until its tab is clicked.
            GameObject page = UIFactory.CreateVerticalGroup(ContentRoot, $"Page_{title}",
                true, false, true, true, 3, new Vector4(2, 2, 2, 2));
            UIFactory.SetLayoutElement(page, flexibleWidth: 9999, flexibleHeight: 9999);

            buildContent(page);

            // Spacer pushes the Back button to the bottom of the page.
            GameObject spacer = UIFactory.CreateUIObject("Spacer", page);
            UIFactory.SetLayoutElement(spacer, flexibleHeight: 9999);

            ButtonRef back = UIFactory.CreateButton(page, "BackBtn", "< Back");
            UIFactory.SetLayoutElement(back.Component.gameObject, minHeight: 25, flexibleWidth: 9999);
            back.OnClick += () => ShowPage(null);

            page.SetActive(false);
            pages[title] = page;

            // The tab button on the main page.
            ButtonRef tab = UIFactory.CreateButton(mainPage, $"Tab_{title}", title);
            UIFactory.SetLayoutElement(tab.Component.gameObject, minHeight: 25, flexibleWidth: 9999);
            tab.OnClick += () => ShowPage(title);
        }

        void ShowPage(string? title)
        {
            mainPage.SetActive(title is null);
            foreach (var (name, page) in pages)
                page.SetActive(name == title);
        }
    }
}
#endif
