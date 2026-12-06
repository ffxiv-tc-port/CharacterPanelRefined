using System.Globalization;
using Dalamud.Game;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.ClientState.Keys;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace CharacterPanelRefined;

public class CharacterPanelRefinedPlugin : IDalamudPlugin {
    internal Configuration Configuration { get; }
    internal GameFunctions GameFunctions { get; }
    internal bool CtrlHeld { get; private set; }

    private readonly CharacterStatusAugments characterStatusAugments;
    private readonly ItemTooltipAugments itemTooltipAugments;
    private readonly ConfigWindow configWindow;

    public CharacterPanelRefinedPlugin(IDalamudPluginInterface pluginInterface) {
        Service.Initialize(pluginInterface);
        // 位移推不出來時只停用品級同步偵測（不擲例外）；放在 Tooltips.Reload 之前，說明文字才會帶上停用標記。
        IlvlSync.Initialize(Service.SigScanner);

        Configuration = Configuration.Get(pluginInterface);
        // 指令的 HelpMessage 在 ConfigWindow 建構時就固定下來,語系必須在那之前套用,
        // 否則 /xlhelp 與插件安裝器的指令清單會永遠停在英文。
        ApplyCulture();
        if (IlvlSync.DisabledReason != null)
            Service.ChatGui?.PrintError(Localization.Chat_IlvlSync_Disabled, "CharacterPanelRefined");
        configWindow = new ConfigWindow(this, pluginInterface);
        GameFunctions = new GameFunctions();
        characterStatusAugments = new CharacterStatusAugments(this);
        itemTooltipAugments = new ItemTooltipAugments(this);

        UpdateLanguage();

        Service.Framework.Update += FrameworkOnUpdate;

        Service.AddonLifecycle.RegisterListener(AddonEvent.PostSetup, "CharacterStatus", characterStatusAugments.OnSetup);
        Service.AddonLifecycle.RegisterListener(AddonEvent.PreFinalize, "CharacterStatus", characterStatusAugments.OnFinalize);
        Service.AddonLifecycle.RegisterListener(AddonEvent.PreRequestedUpdate, "CharacterStatus", (_, a) => characterStatusAugments.RequestedUpdate(a.Addon));
        Service.AddonLifecycle.RegisterListener(AddonEvent.PreRequestedUpdate, "ItemDetail", itemTooltipAugments.RequestedUpdate);
    }

    internal void UpdateLanguage() {
        ApplyCulture();
        characterStatusAugments.ReloadLocs();
    }

    private void ApplyCulture() {
        var lang = "";

        if (Configuration.UseGameLanguage) {
            lang = Service.ClientState.ClientLanguage switch {
                ClientLanguage.English => "",
                ClientLanguage.French => "fr",
                ClientLanguage.German => "de",
                ClientLanguage.Japanese => "ja",
                // TC(台服)客戶端在 Dalamud 13.0.0.16 之後回報 ClientLanguage 7(TraditionalChinese),
                // 舊版回報 4(ChineseSimplified)。用數值比較是為了相容列舉沒有 7 這個名字的舊版 Dalamud。
                (ClientLanguage)4 or (ClientLanguage)5 or (ClientLanguage)7 => "zh-Hant",
                _ => ""
            };
        }

        Localization.Culture = new CultureInfo(lang);
    }

    private void FrameworkOnUpdate(IFramework framework) {
        var ctrlState = Service.KeyState[VirtualKey.CONTROL];
        if (ctrlState == CtrlHeld)
            return;
        CtrlHeld = ctrlState;
        characterStatusAugments.Update();
    }

    public void Dispose() {
        configWindow.Dispose();
        characterStatusAugments.Dispose();
    }
}
