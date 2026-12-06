using System;
using System.Collections.Generic;
using Dalamud.Game.Addon.Lifecycle;
using Dalamud.Game.Addon.Lifecycle.AddonArgTypes;
using Dalamud.Memory;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using FFXIVClientStructs.FFXIV.Client.Graphics;
using FFXIVClientStructs.FFXIV.Client.System.Memory;
using FFXIVClientStructs.FFXIV.Component.GUI;

namespace CharacterPanelRefined;

public sealed unsafe class CharacterStatusAugments(CharacterPanelRefinedPlugin plugin) : IDisposable {
    private readonly Tooltips tooltips = new();
    private readonly GearStats gearStats = new();

    /// <summary>已經回報過「原生沒有可覆寫的說明文字」的項目,同一項只寫一次 log。</summary>
    private readonly HashSet<Tooltips.Entry> missingTooltipSlots = new();

    private readonly HashSet<string> reportedLayoutMismatches = new();
    private bool layoutMismatchEchoed;

    private JobId lastJob;
    // 替代 GCD 列的可見度跟著等級走（等級同步會跨門檻），不只跟著職業。
    private bool lastHasAltGcd;

    /// <summary>「裝備屬性合計」那一列在「裝備等級同步」列有顯示時該待的 Y。</summary>
    private float gearTotalBaseY;

    /// <summary>上一次組裝備 tooltip 時的同步狀態,用來決定要不要重組。</summary>
    private bool gearTooltipSynced;

    private AtkUnitBase* characterStatusPtr;
    private AtkTextNode* dhChancePtr;
    private AtkTextNode* dhDamagePtr;
    private AtkTextNode* detDmgIncreasePtr;
    private AtkTextNode* critDmgPtr;
    private AtkTextNode* critChancePtr;
    private AtkTextNode* critDmgIncreasePtr;
    private AtkTextNode* physMitPtr;
    private AtkTextNode* magicMitPtr;
    private AtkTextNode* sksSpeedIncreasePtr;
    private AtkTextNode* sksGcdPtr;
    private AtkTextNode* spsSpeedIncreasePtr;
    private AtkTextNode* spsGcdPtr;
    private AtkTextNode* spsAltGcdPtr;
    private AtkTextNode* tenMitPtr;
    private AtkTextNode* tenDmgPtr;
    private AtkTextNode* pieManaPtr;
    private AtkTextNode* expectedDamagePtr;
    private AtkTextNode* expectedHealPtr;
    private AtkTextNode* ilvlSyncPtr;
    private AtkResNode* attributesPtr;
    private AtkResNode* offensivePtr;
    private AtkResNode* defensivePtr;
    private AtkResNode* physPropertiesPtr;
    private AtkResNode* gearPtr;
    private AtkResNode* pietyPtr;
    private AtkResNode* tenacityPtr;
    private AtkResNode* spellSpeedPtr;
    private AtkResNode* skillSpeedPtr;
    private AtkTextNode* craftsmanshipBasePtr;
    private AtkTextNode* controlBasePtr;
    private AtkTextNode* cpPtr;
    private AtkTextNode* cpBasePtr;
    private AtkTextNode* gatheringBasePtr;
    private AtkTextNode* perceptionBasePtr;
    private AtkTextNode* gpPtr;
    private AtkTextNode* gpBasePtr;
    private AtkTextNode* gearTotalPtr;
    private AtkCollisionNode* gearTotalCollPtr;

    internal void OnSetup(AddonEvent type, AddonArgs args) {
        // 進場先清空，不可省略（OnFinalize 之外的第二道）：幾組指標只在對應 Show* 設定開啟時才重新賦值，
        // 殘留的會指向已銷毀的節點，而結尾的 characterStatusPtr = atkUnitBase 讓 RequestedUpdate 的位址比對擋不住。
        // 無條件賦值的都在結尾前補回，條件式的保持 null、由使用點判空。
        ClearPointers();

        var atkUnitBase = (AtkUnitBase*)args.Addon.Address;
        // 下面整段沿節點鏈直接寫入；任何一格型別不符就整個不擴充（不留半套 UI），characterStatusPtr 維持 null 讓 RequestedUpdate 不動手。
        var layoutMismatch = CharacterStatusLayout.FindMismatch(atkUnitBase);
        if (layoutMismatch != null) {
            ReportLayoutMismatch(layoutMismatch);
            return;
        }

        var uiState = UIState.Instance();
        var job = (JobId)uiState->PlayerState.CurrentClassJobId;
        var lvl = uiState->PlayerState.CurrentLevel;

        attributesPtr = atkUnitBase->UldManager.SearchNodeById(26);
        var mndNode = attributesPtr->ChildNode;
        mndNode->X = 10;
        SetTooltip((AtkComponentNode*)mndNode, Tooltips.Entry.MainStat);
        mndNode->Y = 40;
        var intNode = mndNode->PrevSiblingNode;
        intNode->X = 10;
        intNode->Y = 40;
        SetTooltip((AtkComponentNode*)intNode, Tooltips.Entry.MainStat);

        var vitalityNode = intNode->PrevSiblingNode;
        vitalityNode->Y = 20;
        SetTooltip((AtkComponentNode*)vitalityNode, Tooltips.Entry.Vitality);

        var attributesHeight = 150;

        var mentProperties = atkUnitBase->UldManager.SearchNodeById(58);
        var magAtkPotency = mentProperties->ChildNode->PrevSiblingNode;
        var healMagPotency = magAtkPotency->PrevSiblingNode;
        if (plugin.Configuration.ShowAvgHealing) {
            healMagPotency->Y = -attributesHeight - 10;
            expectedHealPtr = AddStatRow((AtkComponentNode*)healMagPotency, Localization.Panel_Heal_per_100_Potency, true);
            SetTooltip(expectedHealPtr, Tooltips.Entry.ExpectedHeal);
        } else {
            healMagPotency->ToggleVisibility(false);
        }
        if (plugin.Configuration.ShowAvgDamage) {
            if (plugin.Configuration.ShowAvgHealing)
                attributesHeight += 20;
            magAtkPotency->Y = -attributesHeight - 10;
            magAtkPotency->PrevSiblingNode->ToggleVisibility(false); // header
            expectedDamagePtr = AddStatRow((AtkComponentNode*)magAtkPotency, Localization.Panel_Damage_per_100_Potency, true);
            SetTooltip(expectedDamagePtr, Tooltips.Entry.ExpectedDamage);
        } else {
            magAtkPotency->ToggleVisibility(false);
        }

        var dexNode = vitalityNode->PrevSiblingNode;
        dexNode->Y = 40;
        SetTooltip((AtkComponentNode*)dexNode, Tooltips.Entry.MainStat);
        var strNode = dexNode->PrevSiblingNode;
        strNode->Y = 40;
        SetTooltip((AtkComponentNode*)strNode, Tooltips.Entry.MainStat);

        var offensiveHeight = 130;

        offensivePtr = atkUnitBase->UldManager.SearchNodeById(36);
        offensivePtr->Y = attributesHeight;
        var dh = offensivePtr->ChildNode;
        dh->Y = 120;
        dhChancePtr = AddStatRow((AtkComponentNode*)dh, Localization.Panel_Direct_Hit_Chance);
        if (plugin.Configuration.ShowDhDamageIncrease) {
            offensiveHeight += 20;
            magAtkPotency->Y -= 20;
            healMagPotency->Y -= 20;
            dhDamagePtr = AddStatRow((AtkComponentNode*)dh, Localization.Panel_Damage_Increase);
        }

        SetTooltip(dhChancePtr, Tooltips.Entry.DirectHit);
        var det = dh->PrevSiblingNode;
        det->Y = 80;
        detDmgIncreasePtr = AddStatRow((AtkComponentNode*)det, Localization.Panel_Damage_Increase);
        SetTooltip(detDmgIncreasePtr, Tooltips.Entry.Determination);
        var crit = det->PrevSiblingNode;
        critChancePtr = AddStatRow((AtkComponentNode*)crit, Localization.Panel_Crit_Chance);
        critDmgPtr = AddStatRow((AtkComponentNode*)crit, Localization.Panel_Crit_Damage);
        if (plugin.Configuration.ShowCritDamageIncrease) {
            offensiveHeight += 20;
            dh->Y += 20;
            det->Y += 20;
            magAtkPotency->Y -= 20;
            healMagPotency->Y -= 20;
            critDmgIncreasePtr = AddStatRow((AtkComponentNode*)crit, Localization.Panel_Damage_Increase);
        }

        SetTooltip(critChancePtr, Tooltips.Entry.Crit);

        defensivePtr = atkUnitBase->UldManager.SearchNodeById(44);
        defensivePtr->Y = attributesHeight;
        var magicDef = defensivePtr->ChildNode;
        magicDef->Y = 60;
        magicMitPtr = AddStatRow((AtkComponentNode*)magicDef, Localization.Panel_Magic_Mitigation);
        SetTooltip(magicMitPtr, Tooltips.Entry.MagicDefense);
        var def = magicDef->PrevSiblingNode;
        physMitPtr = AddStatRow((AtkComponentNode*)def, Localization.Panel_Physical_Mitigation);
        SetTooltip(physMitPtr, Tooltips.Entry.Defense);

        mentProperties->X = 0;
        mentProperties->Y = attributesHeight + offensiveHeight;
        spellSpeedPtr = mentProperties->ChildNode;
        magAtkPotency->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false); // Header
        spsSpeedIncreasePtr = AddStatRow((AtkComponentNode*)spellSpeedPtr, Localization.Panel_Skill_Speed_Increase);
        spsGcdPtr = AddStatRow((AtkComponentNode*)spellSpeedPtr, Localization.Panel_GCD);
        spsAltGcdPtr = AddStatRow((AtkComponentNode*)spellSpeedPtr, "");
        SetTooltip(spsSpeedIncreasePtr, Tooltips.Entry.Speed);

        physPropertiesPtr = atkUnitBase->UldManager.SearchNodeById(51);
        physPropertiesPtr->Y = attributesHeight + offensiveHeight + 40;
        skillSpeedPtr = physPropertiesPtr->ChildNode;
        skillSpeedPtr->Y = 20;
        skillSpeedPtr->PrevSiblingNode->ToggleVisibility(false); // Attack Power
        ((AtkTextNode*)skillSpeedPtr->PrevSiblingNode->PrevSiblingNode->ChildNode->PrevSiblingNode)->SetText(Localization.Panel_Speed_Properties);
        sksSpeedIncreasePtr = AddStatRow((AtkComponentNode*)skillSpeedPtr, Localization.Panel_Skill_Speed_Increase);
        sksGcdPtr = AddStatRow((AtkComponentNode*)skillSpeedPtr, Localization.Panel_GCD);
        SetTooltip(sksSpeedIncreasePtr, Tooltips.Entry.Speed);

        gearPtr = atkUnitBase->UldManager.SearchNodeById(80);
        if (plugin.Configuration.ShowGearProperties) {
            gearPtr->Y = attributesHeight + offensiveHeight + 40;
            gearPtr->X = 183;
            var avgItemLevelPtr = (AtkComponentNode*)gearPtr->ChildNode;
            ilvlSyncPtr = AddStatRow(avgItemLevelPtr, Localization.Panel_Item_level_Sync, copyColor: true, expandCollisionNode: false);
            CreateNewTooltip(atkUnitBase, ilvlSyncPtr, Tooltips.Entry.ItemLevelSync);
            if (plugin.Configuration.ShowGearContribution) {
                // ⚠️ 這一列**必須加在裝備等級同步那一列之後**。CreateNewTooltip 會把
                //    「label 的 PrevSiblingNode」整個覆寫掉,前面若還接著別人就會被從兄弟鏈上砍掉
                //    (那一列於是永遠不會被畫出來)。順序反過來就會踩到。
                gearTotalPtr = AddStatRow(avgItemLevelPtr, Localization.Panel_Gear_Total, expandCollisionNode: false);
                gearTotalBaseY = gearTotalPtr->AtkResNode.Y;
                gearTotalCollPtr = AttachRowTooltip(atkUnitBase, gearTotalPtr, Tooltips.Entry.GearContribution);
                // 節點是全新的,舊的計算結果對不上 —— 逼下一次 RequestedUpdate 重算並重寫文字。
                gearStats.Invalidate();
            }
        } else {
            gearPtr->ToggleVisibility(false);
        }

        var roleProp = atkUnitBase->UldManager.SearchNodeById(86);
        roleProp->Y = 60;
        pietyPtr = roleProp->ChildNode;
        pietyPtr->Y = 20;
        pieManaPtr = AddStatRow((AtkComponentNode*)pietyPtr, Localization.Panel_Mana_per_Tick);
        SetTooltip(pieManaPtr, Tooltips.Entry.Piety);
        tenacityPtr = pietyPtr->PrevSiblingNode;
        tenMitPtr = AddStatRow((AtkComponentNode*)tenacityPtr, Localization.Panel_Damage_Mitigation);
        tenDmgPtr = AddStatRow((AtkComponentNode*)tenacityPtr, Localization.Panel_Damage_Increase);
        tenacityPtr->PrevSiblingNode->ToggleVisibility(false); // header
        SetTooltip(tenMitPtr, Tooltips.Entry.Tenacity);

        var craftingPtr = atkUnitBase->UldManager.SearchNodeById(73);
        craftingPtr->X = 0;
        craftingPtr->Y = 80;
        var control = craftingPtr->ChildNode;
        var craftsmanship = control->PrevSiblingNode;
        craftsmanship->PrevSiblingNode->ToggleVisibility(false); // header
        if (plugin.Configuration.ShowDoHDoLStatsWithoutFood) {
            control->Y += 20;
            controlBasePtr = AddStatRow((AtkComponentNode*)control, Localization.Panel_excluding_Consumables);
            cpPtr = AddStatRow((AtkComponentNode*)control, Localization.Panel_CP, copyColor: true, expandCollisionNode: false);
            cpBasePtr = AddStatRow((AtkComponentNode*)control, Localization.Panel_excluding_Consumables, expandCollisionNode: false);
            craftsmanshipBasePtr = AddStatRow((AtkComponentNode*)craftsmanship, Localization.Panel_excluding_Consumables);
        }

        var gatheringPtr = atkUnitBase->UldManager.SearchNodeById(66);
        gatheringPtr->X = 0;
        gatheringPtr->Y = 80;
        var perception = gatheringPtr->ChildNode;
        var gathering = perception->PrevSiblingNode;
        gathering->PrevSiblingNode->ToggleVisibility(false); // header
        if (plugin.Configuration.ShowDoHDoLStatsWithoutFood) {
            perception->Y += 20;
            perceptionBasePtr = AddStatRow((AtkComponentNode*)perception, Localization.Panel_excluding_Consumables);
            gpPtr = AddStatRow((AtkComponentNode*)perception, Localization.Panel_GP, copyColor: true, expandCollisionNode: false);
            gpBasePtr = AddStatRow((AtkComponentNode*)perception, Localization.Panel_excluding_Consumables, expandCollisionNode: false);
            gatheringBasePtr = AddStatRow((AtkComponentNode*)gathering, Localization.Panel_excluding_Consumables);
        }

        characterStatusPtr = atkUnitBase;

        UpdateCharacterPanelForJob(job, lvl);
    }

    /// <summary>視窗銷毀前清掉指向它節點的指標：重開的視窗可能配在同一位址，位址比對擋不住。</summary>
    internal void OnFinalize(AddonEvent type, AddonArgs args) {
        if (characterStatusPtr != null && args.Addon.Address == (nint)characterStatusPtr)
            ClearPointers();
    }

    /// <summary>log 每種不符寫一次；聊天視窗整個插件生命週期只提示一次（只寫 log 使用者容易沒注意到）。</summary>
    private void ReportLayoutMismatch(string mismatch) {
        if (reportedLayoutMismatches.Add(mismatch))
            Service.PluginLog?.Information($"角色視窗的節點結構與預期不符，這次不加擴充：{mismatch}");
        if (layoutMismatchEchoed)
            return;
        layoutMismatchEchoed = true;
        Service.ChatGui?.PrintError(Localization.Chat_Layout_Mismatch, "CharacterPanelRefined");
    }

    private void ToggleCustomTooltipNode(AtkTextNode* node, bool enable) {
        node->AtkResNode.ToggleVisibility(enable);
        node->AtkResNode.PrevSiblingNode->ToggleVisibility(enable);
        if (enable)
            node->AtkResNode.PrevSiblingNode->PrevSiblingNode->NodeFlags |= NodeFlags.EmitsEvents;
        else
            node->AtkResNode.PrevSiblingNode->PrevSiblingNode->NodeFlags &= ~NodeFlags.EmitsEvents;
    }

    private void CreateNewTooltip(AtkUnitBase* parent, AtkTextNode* forTextNode, Tooltips.Entry tooltip) {
        var component = (AtkComponentNode*)forTextNode->AtkResNode.ParentNode;
        var newCollNode = Util.CloneNode((AtkCollisionNode*)component->Component->UldManager.RootNode);
        forTextNode->AtkResNode.PrevSiblingNode->PrevSiblingNode = (AtkResNode*)newCollNode;
        newCollNode->AtkResNode.NextSiblingNode = forTextNode->AtkResNode.PrevSiblingNode;
        newCollNode->AtkResNode.Y = forTextNode->AtkResNode.Y;
        newCollNode->AtkResNode.AtkEventManager.Event = null;
        component->Component->UldManager.UpdateDrawNodeList();

        // 🔴 AtkStage.Instance() 是 isPointer:true 的靜態位址，會合法回 null；裸解參考是攔不到的 AVE。
        //    判空刻意放在 GetUISpace()->Create 之前：先配置再放棄會漏掉那塊 UI 記憶體。
        //    取不到就不掛 tooltip —— 上面的節點都已建好，差別只是滑過去沒有說明文字。
        var stage = AtkStage.Instance();
        if (stage == null) return;

        var tooltipArgs = IMemorySpace.GetUISpace()->Create<AtkTooltipManager.AtkTooltipArgs>();
        tooltipArgs->TextArgs.Text = (byte*)tooltips[tooltip];
        stage->TooltipManager.AttachTooltip(AtkTooltipManager.AtkTooltipType.Text, parent->Id, (AtkResNode*)newCollNode, tooltipArgs);
    }

    /// <summary>
    /// 幫某一列掛上自己的 tooltip 碰撞節點。與上面的 CreateNewTooltip 的差別是:
    /// **它不會把後面的兄弟節點砍掉**。CreateNewTooltip 直接對
    /// <c>label-&gt;PrevSiblingNode</c> 賦值,原本掛在那裡的整段鏈就此消失,
    /// 只有在該列是這個元件裡最後加上去的一列時才剛好沒事。
    /// 這裡把新節點**插進**鏈裡(前後都接好),所以加幾列都不會互相吃掉。
    /// </summary>
    /// <returns>新建的碰撞節點;任何一步取不到東西就回 null(代表這一列沒有 tooltip,其餘照常)。</returns>
    private AtkCollisionNode* AttachRowTooltip(AtkUnitBase* parent, AtkTextNode* forTextNode, Tooltips.Entry tooltip) {
        if (parent == null || forTextNode == null)
            return null;
        var component = (AtkComponentNode*)forTextNode->AtkResNode.ParentNode;
        if (component == null || component->Component == null)
            return null;
        var rootNode = component->Component->UldManager.RootNode;
        if (rootNode == null)
            return null;
        var labelNode = forTextNode->AtkResNode.PrevSiblingNode;
        if (labelNode == null)
            return null;

        // 🔴 AtkStage.Instance() 是 isPointer:true 的靜態位址,會合法回 null;裸解參考是攔不到的 AVE。
        //    判空放在配置 UI 記憶體之前 —— 先配置再放棄會漏掉那一塊。
        var stage = AtkStage.Instance();
        if (stage == null)
            return null;
        var uiSpace = IMemorySpace.GetUISpace();
        if (uiSpace == null)
            return null;

        var newCollNode = Util.CloneNode((AtkCollisionNode*)rootNode);
        var tail = labelNode->PrevSiblingNode;
        newCollNode->AtkResNode.PrevSiblingNode = tail;
        if (tail != null)
            tail->NextSiblingNode = (AtkResNode*)newCollNode;
        labelNode->PrevSiblingNode = (AtkResNode*)newCollNode;
        newCollNode->AtkResNode.NextSiblingNode = labelNode;
        newCollNode->AtkResNode.Y = forTextNode->AtkResNode.Y;
        newCollNode->AtkResNode.AtkEventManager.Event = null;
        component->Component->UldManager.UpdateDrawNodeList();

        var tooltipArgs = uiSpace->Create<AtkTooltipManager.AtkTooltipArgs>();
        if (tooltipArgs == null)
            return newCollNode;
        tooltipArgs->TextArgs.Text = (byte*)tooltips[tooltip];
        stage->TooltipManager.AttachTooltip(AtkTooltipManager.AtkTooltipType.Text, parent->Id, (AtkResNode*)newCollNode, tooltipArgs);
        return newCollNode;
    }

    /// <summary>
    /// 搬動節點的 Y。等同於 AtkResNode::SetYFloat(判空 → 值有變就把 DrawFlags 的 bit0 設起來 → 寫 +0x48 的 Y)。
    /// 自己做是為了不為了搬一個 Y 就多欠一個特徵碼相依 —— 特徵碼在台服對不上是靜默的。
    /// </summary>
    private static void SetNodeY(AtkResNode* node, float y) {
        if (node == null || Math.Abs(node->Y - y) < 0.01f)
            return;
        node->DrawFlags |= 1;
        node->Y = y;
    }

    private AtkTextNode* AddStatRow(AtkComponentNode* parentNode, string label, bool hideOriginal = false, bool copyColor = false, bool expandCollisionNode = true) {
        var collisionNode = parentNode->Component->UldManager.RootNode;
        if (!hideOriginal) {
            parentNode->AtkResNode.Height += 20;
            if (expandCollisionNode)
                collisionNode->Height += 20;
        }

        var numberNode = (AtkTextNode*)collisionNode->PrevSiblingNode;
        var labelNode = (AtkTextNode*)numberNode->AtkResNode.PrevSiblingNode;
        var newNumberNode = Util.CloneNode(numberNode);
        var prevSiblingNode = labelNode->AtkResNode.PrevSiblingNode;
        labelNode->AtkResNode.PrevSiblingNode = (AtkResNode*)newNumberNode;
        newNumberNode->AtkResNode.NextSiblingNode = (AtkResNode*)labelNode;
        newNumberNode->AtkResNode.Y = parentNode->AtkResNode.Height - 24;
        if (!copyColor)
            newNumberNode->TextColor = new ByteColor { A = 0xFF, R = 0xA0, G = 0xA0, B = 0xA0 };
        newNumberNode->NodeText.StringPtr = (byte*)MemoryHelper.GameAllocateUi((ulong)newNumberNode->NodeText.BufSize);
        var newLabelNode = Util.CloneNode(labelNode);
        newNumberNode->AtkResNode.PrevSiblingNode = (AtkResNode*)newLabelNode;
        newLabelNode->AtkResNode.PrevSiblingNode = prevSiblingNode;
        if (prevSiblingNode != null)
            prevSiblingNode->NextSiblingNode = (AtkResNode*)newLabelNode;
        newLabelNode->AtkResNode.NextSiblingNode = (AtkResNode*)newNumberNode;
        newLabelNode->AtkResNode.Y = parentNode->AtkResNode.Height - 24;
        if (!copyColor)
            newLabelNode->TextColor = new ByteColor { A = 0xFF, R = 0xA0, G = 0xA0, B = 0xA0 };
        newLabelNode->NodeText.StringPtr = (byte*)MemoryHelper.GameAllocateUi((ulong)newLabelNode->NodeText.BufSize);
        newLabelNode->SetText(label);
        if (hideOriginal) {
            labelNode->AtkResNode.ToggleVisibility(false);
            numberNode->TextColor.A = 0; // toggle visibility doesn't work since it's constantly updated by the game
        }

        parentNode->Component->UldManager.UpdateDrawNodeList();

        return newNumberNode;
    }

    private void SetTooltip(AtkComponentNode* parentNode, Tooltips.Entry entry) {
        if (!plugin.Configuration.ShowTooltips)
            return;
        if (parentNode == null)
            return;
        if (parentNode->Component == null)
            return;
        var collisionNode = parentNode->Component->UldManager.RootNode;
        if (collisionNode == null)
            return;

        // AtkStage.Instance() 會合法回 null，裸解參考是攔不到的 AVE。
        //    取不到就不改 tooltip 文字（維持原文），與上面 collisionNode == null 同一條放棄路徑。
        var stage = AtkStage.Instance();
        if (stage == null)
            return;

        // StdMap 的索引子對「不存在的鍵」不是回 null,而是**先插入一個預設值**再回傳 ref;Pointer<AtkTooltipInfo> 的預設值是 null,
        // 緊接著的 .Value-> 解參考就是攔不到的 AVE ⇒ 一律走 TryGetValuePointer:它既不會插入垃圾項,也不會讓我們解到 null。
        // 判準是「原生有沒有替這個碰撞節點掛過 tooltip」;治癒魔力(ExpectedHeal)與魔法攻擊力(ExpectedDamage)那兩處離線證不了。
        // 取不到就只跳過這一列的說明文字,其餘呼叫點照常(一列失敗不能拖垮其他列)。
        ref var ttMgr = ref stage->TooltipManager;
        if (!ttMgr.TooltipMap.TryGetValuePointer(collisionNode, out var ttSlot) || ttSlot == null) {
            WarnMissingTooltipSlot(entry);
            return;
        }

        var ttMsg = ttSlot->Value;
        if (ttMsg == null) {
            WarnMissingTooltipSlot(entry);
            return;
        }

        ttMsg->AtkTooltipArgs.TextArgs.Text = (byte*)tooltips[entry];
    }

    /// <summary>
    /// 這一列原生沒有可覆寫的說明文字時寫一則診斷。同一項只寫一次,免得每次開角色面板都洗版。
    /// </summary>
    private void WarnMissingTooltipSlot(Tooltips.Entry entry) {
        if (!missingTooltipSlots.Add(entry))
            return;
        Service.PluginLog?.Information($"角色面板:這一列原生沒有可覆寫的說明文字,已跳過該列的說明({entry})");
    }

    private void SetTooltip(AtkTextNode* node, Tooltips.Entry entry) {
        SetTooltip((AtkComponentNode*)node->AtkResNode.ParentNode, entry);
    }

    internal void RequestedUpdate(IntPtr addon) {
        if (addon != (IntPtr)characterStatusPtr) {
            ClearPointers();
            return;
        }

        var uiState = UIState.Instance();
        var lvl = uiState->PlayerState.CurrentLevel;
        var levelModifier = LevelModifiers.LevelTable[lvl];
        var statInfo = new StatInfo();

        var dh = Equations.CalcDh(uiState->PlayerState.Attributes[(int)Attributes.DirectHit], ref statInfo, levelModifier);
        dhChancePtr->SetText($"{statInfo.DisplayValue:P1}");
        if (dhDamagePtr != null)
            dhDamagePtr->SetText($"{statInfo.DisplayValue * 0.25:P1}");
        tooltips.Update(Tooltips.Entry.DirectHit, statInfo);

        var det = Equations.CalcDet(uiState->PlayerState.Attributes[(int)Attributes.Determination], ref statInfo, levelModifier);
        tooltips.Update(Tooltips.Entry.Determination, statInfo);
        detDmgIncreasePtr->SetText($"{statInfo.DisplayValue:P1}");

        var critRate = Equations.CalcCritRate(uiState->PlayerState.Attributes[(int)Attributes.CriticalHit], ref statInfo, levelModifier);
        tooltips.Update(Tooltips.Entry.Crit, statInfo);
        critChancePtr->SetText($"{statInfo.DisplayValue:P1}");

        var critDmg = Equations.CalcCritDmg(uiState->PlayerState.Attributes[(int)Attributes.CriticalHit], ref statInfo, levelModifier);
        critDmgPtr->SetText($"{statInfo.DisplayValue:P1}");
        if (critDmgIncreasePtr != null)
            critDmgIncreasePtr->SetText($"{critRate * (critDmg - 1):P1}");

        Equations.CalcMagicDef(uiState->PlayerState.Attributes[(int)Attributes.MagicDefense], ref statInfo, levelModifier);
        magicMitPtr->SetText($"{statInfo.DisplayValue:P0}");
        tooltips.Update(Tooltips.Entry.MagicDefense, statInfo);

        Equations.CalcDef(uiState->PlayerState.Attributes[(int)Attributes.Defense], ref statInfo, levelModifier);
        physMitPtr->SetText($"{statInfo.DisplayValue:P0}");
        tooltips.Update(Tooltips.Entry.Defense, statInfo);

        var (ilvlSync, ilvlSyncType) = IlvlSync.GetCurrentIlvlSync();
        // 偵測停用又在副本／公共內容裡：同步品級不知道，列照樣顯示並標「?」，不要藏成「沒有同步」。
        var syncUnknown = IlvlSync.IsSyncUnknown();
        var showSyncRow = ilvlSync != null || syncUnknown;
        if (ilvlSyncPtr != null) {
            ToggleCustomTooltipNode(ilvlSyncPtr, showSyncRow);
            if (showSyncRow) {
                ilvlSyncPtr->SetText(syncUnknown ? $"{ilvlSync}?" : $"{ilvlSync}");
            }
        }

        var jobId = (JobId)uiState->PlayerState.CurrentClassJobId;

        if (gearTotalPtr != null) {
            // 沒有裝等同步時「裝備等級同步」那一列是隱藏的,會在上面留一個 20px 的空行。
            // 把本列往上補回去,不要讓面板中間開一個洞。
            var gearY = !showSyncRow ? gearTotalBaseY - 20 : gearTotalBaseY;
            SetNodeY((AtkResNode*)gearTotalPtr, gearY);
            SetNodeY(gearTotalPtr->AtkResNode.PrevSiblingNode, gearY);
            if (gearTotalCollPtr != null)
                SetNodeY((AtkResNode*)gearTotalCollPtr, gearY);

            var allStats = plugin.Configuration.GearTotalAllStats;
            var synced = ilvlSync != null;
            // 重算要對每個部位的每個屬性各呼叫兩次遊戲函式,只在裝備/職業/設定變動時做。
            if (gearStats.Update(jobId, allStats) || gearTooltipSynced != synced) {
                gearTooltipSynced = synced;
                // 🔴 讀不到就要在列上看得見。把未知寫成 0 會直接誤導使用者,
                //    所以完全讀不到是「?」,只讀到一部分是「數字?」。
                gearTotalPtr->SetText(!gearStats.Available
                    ? "?"
                    : gearStats.Complete
                        ? gearStats.Total.ToString("N0")
                        : $"{gearStats.Total:N0}?");
                tooltips.UpdateGearContribution(gearStats, jobId, allStats, synced);
            }
        }

        StatInfo gcdMain = new(), gcdAlt = new();
        var altGcd = jobId.AltGcd(lvl);
        var gcdMod = jobId.GcdMod(lvl);
        var withMod = gcdMod != null && plugin.CtrlHeld != gcdMod.Passive;
        Equations.CalcSpeed(uiState->PlayerState.Attributes[jobId.IsCaster() ? (int)Attributes.SpellSpeed : (int)Attributes.SkillSpeed], ref statInfo,
            ref gcdMain, ref gcdAlt, levelModifier, altGcd, withMod ? gcdMod : null, out var baseGcd, out var altBaseGcd);
        tooltips.UpdateSpeed(statInfo, gcdMain, gcdAlt, baseGcd, altBaseGcd, !plugin.CtrlHeld ? gcdMod : null);
        if (jobId.IsCaster()) {
            spsSpeedIncreasePtr->SetText($"{statInfo.DisplayValue:P1}");
            ((AtkTextNode*)spsGcdPtr->AtkResNode.PrevSiblingNode)->SetText($"{Localization.Panel_GCD}{(withMod ? $" ({gcdMod!.Abbrev})" : "")}");
            spsGcdPtr->SetText($"{gcdMain.DisplayValue:N2}s");
            if (altGcd != null) {
                ((AtkTextNode*)spsAltGcdPtr->AtkResNode.PrevSiblingNode)->SetText($"{altGcd.Name}{(withMod ? $" ({gcdMod!.Abbrev})" : "")}");
                spsAltGcdPtr->SetText($"{gcdAlt.DisplayValue:N2}s");
            }
        } else {
            sksSpeedIncreasePtr->SetText($"{statInfo.DisplayValue:P1}");
            ((AtkTextNode*)sksGcdPtr->AtkResNode.PrevSiblingNode)->SetText($"{Localization.Panel_GCD}{(withMod ? $" ({gcdMod!.Abbrev})" : "")}");
            sksGcdPtr->SetText($"{gcdMain.DisplayValue:N2}s");
        }

        Equations.CalcPiety(uiState->PlayerState.Attributes[(int)Attributes.Piety], ref statInfo, levelModifier);
        pieManaPtr->SetText($"{statInfo.DisplayValue:N0}");
        tooltips.Update(Tooltips.Entry.Piety, statInfo);

        Equations.CalcTenacityMit(uiState->PlayerState.Attributes[(int)Attributes.Tenacity], ref statInfo, levelModifier);
        tenMitPtr->SetText($"{statInfo.DisplayValue:P1}");
        var tenDmg = new StatInfo();
        var ten = Equations.CalcTenacityDmg(uiState->PlayerState.Attributes[(int)Attributes.Tenacity], ref tenDmg, levelModifier);
        tenDmgPtr->SetText($"{tenDmg.DisplayValue:P1}");
        tooltips.UpdateTenacity(Tooltips.Entry.Tenacity, statInfo, tenDmg);

        Equations.CalcHp(uiState, jobId, out var hpPerVitality, out var hpModifier);
        tooltips.UpdateVitality(jobId.ToString(), hpPerVitality, hpModifier);

        if (expectedDamagePtr != null || expectedHealPtr != null) {
            var (avgDamage, normalDamage, critDamage, avgHeal, normalHeal, critHeal) =
                Equations.CalcExpectedOutput(uiState, jobId, det, critDmg, critRate, dh, ten, levelModifier, ilvlSync, ilvlSyncType);
            if (expectedDamagePtr != null) {
                expectedDamagePtr->SetText(Tooltips.FormatOutput(avgDamage, syncUnknown));
                tooltips.UpdateExpectedOutput(Tooltips.Entry.ExpectedDamage, normalDamage, critDamage);
            }

            if (expectedHealPtr != null) {
                expectedHealPtr->SetText(Tooltips.FormatOutput(avgHeal, syncUnknown));
                tooltips.UpdateExpectedOutput(Tooltips.Entry.ExpectedHeal, normalHeal, critHeal);
            }
        }

        // 設定閘門是設定值檢查、不是判空:OnSetup 當下這個設定是關的(這 8 個指標＝null),使用者接著在 /cprconfig 勾開,
        // 本函式的設定閘門立刻變 true(設定是即時讀的)但節點還沒建;面板開著時按一次 Ctrl 就會走 Update() → RequestedUpdate() 走到這裡。
        // 所以設定閘門裡面還要逐個判空。
        if (plugin.Configuration.ShowDoHDoLStatsWithoutFood) {
            if (jobId.IsCrafter()) {
                if (craftsmanshipBasePtr != null && controlBasePtr != null && cpPtr != null && cpBasePtr != null) {
                    var fd = Equations.EstimateBaseStats(uiState);
                    craftsmanshipBasePtr->SetText(fd.GetValueOrDefault(Attributes.Craftsmanship, uiState->PlayerState.Attributes[(int)Attributes.Craftsmanship])
                        .ToString());
                    controlBasePtr->SetText(fd.GetValueOrDefault(Attributes.Control, uiState->PlayerState.Attributes[(int)Attributes.Control]).ToString());
                    cpPtr->SetText(uiState->PlayerState.Attributes[(int)Attributes.MaxCp].ToString());
                    cpBasePtr->SetText(fd.GetValueOrDefault(Attributes.MaxCp, uiState->PlayerState.Attributes[(int)Attributes.MaxCp]).ToString());
                }
            } else if (jobId.IsGatherer()) {
                if (gatheringBasePtr != null && perceptionBasePtr != null && gpPtr != null && gpBasePtr != null) {
                    var fd = Equations.EstimateBaseStats(uiState);
                    gatheringBasePtr->SetText(fd.GetValueOrDefault(Attributes.Gathering, uiState->PlayerState.Attributes[(int)Attributes.Gathering])
                        .ToString());
                    perceptionBasePtr->SetText(fd.GetValueOrDefault(Attributes.Perception, uiState->PlayerState.Attributes[(int)Attributes.Perception])
                        .ToString());
                    gpPtr->SetText(uiState->PlayerState.Attributes[(int)Attributes.MaxGp].ToString());
                    gpBasePtr->SetText(fd.GetValueOrDefault(Attributes.MaxGp, uiState->PlayerState.Attributes[(int)Attributes.MaxGp]).ToString());
                }
            }
        }

        if (jobId != lastJob || (altGcd != null) != lastHasAltGcd) {
            UpdateCharacterPanelForJob(jobId, lvl);
        }
    }

    private void UpdateCharacterPanelForJob(JobId job, int lvl) {
        if (job.IsCrafter() || job.IsGatherer()) {
            attributesPtr->ChildNode->ToggleVisibility(false);
            attributesPtr->ChildNode->PrevSiblingNode->ToggleVisibility(false);
            attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false);
            attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false);
            offensivePtr->ToggleVisibility(false);
            defensivePtr->ToggleVisibility(false);
            physPropertiesPtr->ToggleVisibility(false);
            // 製作職/採集職原本一律隱藏整個「裝備」區塊(平均裝備等級、裝備等級同步,以及本外掛加的「裝備屬性合計」都在裡面)。
            // 開了設定就照一般職業那條規則顯示(仍然要 ShowGearProperties,否則節點在 OnSetup 根本沒佈置)。
            // ⚠️ 刻意不搬位置:節點在 OnSetup 已經放在右欄(X=183),而製作職/採集職那幾塊都在左欄(X=0),兩邊不會蓋到;
            // 另外挑一個 Y 沒有實機就驗不了,不值得為了排版冒險。
            gearPtr->ToggleVisibility(plugin.Configuration.ShowGearProperties && plugin.Configuration.ShowGearSectionForDoHDoL);
            if (expectedDamagePtr != null)
                expectedDamagePtr->AtkResNode.ParentNode->ToggleVisibility(false);
            if (expectedHealPtr != null)
                expectedHealPtr->AtkResNode.ParentNode->ToggleVisibility(false);
        } else {
            offensivePtr->ToggleVisibility(true);
            defensivePtr->ToggleVisibility(true);
            physPropertiesPtr->ToggleVisibility(true);
            if (plugin.Configuration.ShowGearProperties)
                gearPtr->ToggleVisibility(true);
            if (expectedDamagePtr != null)
                expectedDamagePtr->AtkResNode.ParentNode->ToggleVisibility(true);
            if (expectedHealPtr != null)
                expectedHealPtr->AtkResNode.ParentNode->ToggleVisibility(true);
            if (job.IsCaster()) {
                skillSpeedPtr->ToggleVisibility(false);
                spellSpeedPtr->ToggleVisibility(true);
                skillSpeedPtr->ToggleVisibility(false);
                spellSpeedPtr->ToggleVisibility(true);
                spsAltGcdPtr->AtkResNode.ToggleVisibility(job.AltGcd(lvl) != null);
                spsAltGcdPtr->AtkResNode.PrevSiblingNode->ToggleVisibility(job.AltGcd(lvl) != null);
                if (job.UsesMind()) {
                    attributesPtr->ChildNode->ToggleVisibility(true);
                    attributesPtr->ChildNode->PrevSiblingNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false);
                    pietyPtr->ToggleVisibility(true);
                    tenacityPtr->ToggleVisibility(false);
                } else {
                    attributesPtr->ChildNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->ToggleVisibility(true);
                    attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false);
                    pietyPtr->ToggleVisibility(false);
                    tenacityPtr->ToggleVisibility(false);
                }
            } else {
                skillSpeedPtr->ToggleVisibility(true);
                spellSpeedPtr->ToggleVisibility(false);
                if (job.UsesDexterity()) {
                    attributesPtr->ChildNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(true);
                    attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false);
                    pietyPtr->ToggleVisibility(false);
                    tenacityPtr->ToggleVisibility(false);
                } else {
                    attributesPtr->ChildNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(false);
                    attributesPtr->ChildNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->PrevSiblingNode->ToggleVisibility(true);
                    pietyPtr->ToggleVisibility(false);
                    tenacityPtr->ToggleVisibility(job.UsesTenacity());
                }
            }
        }

        lastJob = job;
        lastHasAltGcd = job.AltGcd(lvl) != null;
    }

    internal void Update() {
        // AtkStage.Instance() 是 [StaticAddress(..., isPointer: true)]：產生器讀「指標的位址」再解參考一層，遊戲尚未建立單例時回 null
        // （非 isPointer 的那種才保證不回 null，是擲 InvalidOperationException）。RaptureAtkUnitManager 又是 AtkStage +0x20 的裸欄位，同樣可能是 null。
        // 裸解參考 null 原生指標是攔不到的 AVE；取不到就整段跳過，與既有的 charStatus == null 同一條路徑（這一輪不更新面板）。
        var stage = AtkStage.Instance();
        if (stage == null) return;
        var raptureAtkUnitManager = stage->RaptureAtkUnitManager;
        if (raptureAtkUnitManager == null) return;

        var charStatus = raptureAtkUnitManager->GetAddonByName("CharacterStatus");
        if (charStatus != null && charStatus->IsVisible) {
            RequestedUpdate((IntPtr)charStatus);

            // ⚠️ 「重新整理當前 tooltip」那段已整段移除。原本的程式碼是:
            //     var tooltipManager  = &AtkStage.Instance()->TooltipManager;
            //     var currentTooltipNode = ((AtkResNode**)tooltipManager)[4];   // = +0x20
            //     if (currentTooltipNode == null) return;
            //     plugin.GameFunctions.AtkTooltipManagerShowNodeTooltip(tooltipManager, currentTooltipNode);

            // 刻意整段移除而不是加防護:現行 ClientStructs 的 AtkTooltipManager 在 +0x20 沒有任何具名欄位,那 8 bytes 內容未知,
            // 卻被當成 AtkResNode* 交給特徵碼掃來的原生函式解參考;要驗證它是不是節點就得讀 node->Type,那本身就是對可疑指標的解參考,
            // == null 擋不住計數器/旗標/其他物件指標,例外隔離也無效。
            // 代價:按 Ctrl 時已顯示的 tooltip 不會立即重繪,要移開滑鼠再移回來;核心的 RequestedUpdate 不受影響。
            // 要恢復必須先離線確認 AtkTooltipManager+0x20 確實是當前 tooltip 的節點指標,或改用 CS 已具名的 TooltipMap 走訪。
        }
    }

    private void ClearPointers() {
        characterStatusPtr = null;
        dhChancePtr = null;
        dhDamagePtr = null;
        detDmgIncreasePtr = null;
        critDmgPtr = null;
        critChancePtr = null;
        critDmgIncreasePtr = null;
        physMitPtr = null;
        magicMitPtr = null;
        sksSpeedIncreasePtr = null;
        sksGcdPtr = null;
        spsSpeedIncreasePtr = null;
        spsGcdPtr = null;
        spsAltGcdPtr = null;
        tenMitPtr = null;
        tenDmgPtr = null;
        pieManaPtr = null;
        expectedDamagePtr = null;
        expectedHealPtr = null;
        ilvlSyncPtr = null;
        attributesPtr = null;
        offensivePtr = null;
        defensivePtr = null;
        physPropertiesPtr = null;
        gearPtr = null;
        pietyPtr = null;
        tenacityPtr = null;
        spellSpeedPtr = null;
        skillSpeedPtr = null;
        craftsmanshipBasePtr = null;
        controlBasePtr = null;
        cpPtr = null;
        cpBasePtr = null;
        gatheringBasePtr = null;
        perceptionBasePtr = null;
        gpPtr = null;
        gpBasePtr = null;
        gearTotalPtr = null;
        gearTotalCollPtr = null;
    }

    public void ReloadLocs() {
        tooltips.Reload();
    }

    /// <summary>只在框架執行緒呼叫（manifest CanUnloadAsync=false）。</summary>
    public void Dispose() {
        ClearPointers();
        // 視窗還在時，原生說明文字與自建 tooltip 參數仍指著這些緩衝區，遊戲滑過時才讀；釋放＝讀已釋放的堆積。
        if (CharacterStatusAddonExists()) {
            Service.PluginLog?.Information("角色視窗開著，說明文字緩衝區刻意保留不釋放（約 56 KB）");
            tooltips.DisposeKeepingBuffers();
        } else {
            tooltips.Dispose();
        }
    }

    private static bool CharacterStatusAddonExists() {
        var stage = AtkStage.Instance();
        if (stage == null) return false;
        var raptureAtkUnitManager = stage->RaptureAtkUnitManager;
        if (raptureAtkUnitManager == null) return false;
        return raptureAtkUnitManager->GetAddonByName("CharacterStatus") != null;
    }
}
