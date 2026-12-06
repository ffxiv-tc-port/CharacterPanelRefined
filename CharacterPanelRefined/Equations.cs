using System;
using System.Collections.Generic;
using System.Linq;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.UI;
using Lumina.Excel.Sheets;

namespace CharacterPanelRefined;

public class Equations {
    // 遊戲把「目前裝備的主手」那一列 Item 資料快取在 InventoryManager 內一塊 ClientStructs 沒有具名的區域
    // (0x2440~0x3620 之間);下面這組位移對應全球 7.1 之後的版面。它們是寫死的,遊戲改 Item 表的欄位配置就會靜默失效
    // (算出來的武器威力變成別的欄位或 0),所以只放在這裡一份 —— 測試會用同一組常數注入,不要再抄第二份數字出去。
    internal const int EquippedWeaponDataOffset = 9360;
    internal const int WeaponPhysicalDamageIndex = 20;
    internal const int WeaponMagicDamageIndex = 21;
    internal const int WeaponHqBonusIndex = 33;
    internal const int WeaponEquipLevelIndex = 39;

    public static double CalcDh(int dh, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = dh;
        var cVal = statInfo.DisplayValue = Math.Floor(550d * (dh - lvlModifier.Sub) / lvlModifier.Div) / 1000d;
        statInfo.PrevTier = (int)Math.Ceiling(cVal * 1000d * lvlModifier.Div / 550d + lvlModifier.Sub);
        statInfo.NextTier = (int)Math.Ceiling((cVal + 0.001) * 1000d * lvlModifier.Div / 550d + lvlModifier.Sub);
        statInfo.PointsPerTier = lvlModifier.Div / 550d;
        return cVal;
    }

    public static double CalcDet(int det, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = det;
        var cVal = statInfo.DisplayValue = Math.Floor(140d * (det - lvlModifier.Main) / lvlModifier.Div) / 1000d;
        statInfo.PrevTier = (int)Math.Ceiling(cVal * 1000d * lvlModifier.Div / 140d + lvlModifier.Main);
        statInfo.NextTier = (int)Math.Ceiling((cVal + 0.001) * 1000d * lvlModifier.Div / 140d + lvlModifier.Main);
        statInfo.PointsPerTier = lvlModifier.Div / 140d;
        return cVal;
    }

    public static double CalcCritRate(int crit, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = crit;
        var cVal = statInfo.DisplayValue = Math.Floor(200d * (crit - lvlModifier.Sub) / lvlModifier.Div + 50) / 1000d;
        statInfo.PrevTier = (int)Math.Ceiling((cVal * 1000d - 50.0000001) * lvlModifier.Div / 200d + lvlModifier.Sub);
        statInfo.NextTier = (int)Math.Ceiling(((cVal + 0.001) * 1000d - 50.0000001) * lvlModifier.Div / 200d + lvlModifier.Sub);
        statInfo.PointsPerTier = lvlModifier.Div / 200d;
        return cVal;
    }

    public static double CalcCritDmg(int crit, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = crit;
        var cVal = statInfo.DisplayValue = Math.Floor(200d * (crit - lvlModifier.Sub) / lvlModifier.Div + 1400) / 1000d;
        statInfo.PrevTier = (int)Math.Ceiling((cVal * 1000d - 1400.0000001) * lvlModifier.Div / 200d + lvlModifier.Sub);
        statInfo.NextTier = (int)Math.Ceiling(((cVal + 0.001) * 1000d - 1400.0000001) * lvlModifier.Div / 200d + lvlModifier.Sub);
        statInfo.PointsPerTier = lvlModifier.Div / 200d;
        return cVal;
    }

    public static void CalcDef(int def, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = def;
        var cVal = statInfo.DisplayValue = Math.Floor(15d * def / lvlModifier.Div) / 100d;
        statInfo.PrevTier = (int)Math.Ceiling(cVal * 100d * lvlModifier.Div / 15d);
        statInfo.NextTier = (int)Math.Ceiling((cVal + 0.01) * 100d * lvlModifier.Div / 15d);
        statInfo.PointsPerTier = lvlModifier.Div / 15d;
    }

    public static void CalcMagicDef(int def, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = def;
        var cVal = statInfo.DisplayValue = Math.Floor(15d * def / lvlModifier.Div) / 100d;
        statInfo.PrevTier = (int)Math.Ceiling(cVal * 100d * lvlModifier.Div / 15d);
        statInfo.NextTier = (int)Math.Ceiling((cVal + 0.01) * 100d * lvlModifier.Div / 15d);
        statInfo.PointsPerTier = lvlModifier.Div / 15d;
    }

    public static void CalcTenacityMit(int ten, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = ten;
        var cVal = statInfo.DisplayValue = Math.Floor(200d * (ten - lvlModifier.Sub) / lvlModifier.Div) / 1000d;
        statInfo.PrevTier = (int)Math.Ceiling(cVal * 1000d * lvlModifier.Div / 200d + lvlModifier.Sub);
        statInfo.NextTier = (int)Math.Ceiling((cVal + 0.001) * 1000d * lvlModifier.Div / 200d + lvlModifier.Sub);
        statInfo.PointsPerTier = lvlModifier.Div / 200d;
    }

    public static double CalcTenacityDmg(int ten, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = ten;
        var cVal = statInfo.DisplayValue = Math.Floor(112d * (ten - lvlModifier.Sub) / lvlModifier.Div) / 1000d;
        statInfo.PrevTier = (int)Math.Ceiling(cVal * 1000d * lvlModifier.Div / 112d + lvlModifier.Sub);
        statInfo.NextTier = (int)Math.Ceiling((cVal + 0.001) * 1000d * lvlModifier.Div / 112d + lvlModifier.Sub);
        statInfo.PointsPerTier = lvlModifier.Div / 112d;
        return cVal;
    }

    public static void CalcPiety(int pie, ref StatInfo statInfo, in LevelModifier lvlModifier) {
        statInfo.CurrentValue = pie;
        var cVal = Math.Floor(150d * (pie - lvlModifier.Main) / lvlModifier.Div);
        statInfo.DisplayValue = cVal + 200;
        statInfo.PrevTier = (int)Math.Ceiling(cVal * lvlModifier.Div / 150d + lvlModifier.Main);
        statInfo.NextTier = (int)Math.Ceiling((cVal + 1) * lvlModifier.Div / 150d + lvlModifier.Main);
        statInfo.PointsPerTier = lvlModifier.Div / 150d;
    }

    public static void CalcSpeed(int speed, ref StatInfo statInfo, ref StatInfo gcdMain, ref StatInfo gcdAlt, in LevelModifier lvlModifier, in AlternateGcd? altGcd, in GcdModifier? mod, out int baseModGcd, out int? altBaseModGcd) {
        var (_, sub, div) = lvlModifier;
        var modifier = mod?.Mod ?? 0;

        int SpeedCalc(double gcd, double spd) =>
            (int)Math.Floor(Math.Floor((1000.0 + Math.Ceiling(130.0 * (sub - spd) / div)) * gcd / 100d) * (100d - modifier) / 1000d);

        int TierCalc(double curVal, int gcd) =>
            -(int)Math.Floor(Math.Floor(Math.Ceiling(curVal * 100d * 1000d / (100d - modifier) - 0.01d) * 100 / gcd - 1000.01d) * div / 130d - sub);

        statInfo.CurrentValue = speed;
        var cVal = statInfo.DisplayValue = Math.Floor(130d * (speed - sub) / div) / 1000d;
        statInfo.PrevTier = (int)Math.Ceiling(cVal * 1000d * div / 130d + sub);
        statInfo.NextTier = (int)Math.Ceiling((cVal + 0.001) * 1000d * div / 130d + sub);
        statInfo.PointsPerTier = div / 130d;
        gcdMain.CurrentValue = speed;
        cVal = gcdMain.DisplayValue = SpeedCalc(250, speed) / 100d;
        baseModGcd = modifier != 0 ? SpeedCalc(250, sub) : 250;
        gcdMain.PrevTier = cVal < baseModGcd / 100d ? TierCalc(cVal + 0.01, 250) : sub;
        gcdMain.NextTier = TierCalc(cVal, 250);
        gcdMain.PointsPerTier = div / 130d * 1000d / baseModGcd;
        if (altGcd != null) {
            gcdAlt.CurrentValue = speed;
            cVal = gcdAlt.DisplayValue = SpeedCalc(altGcd.Gcd, speed) / 100d;
            altBaseModGcd = modifier != 0 ? SpeedCalc(altGcd.Gcd, sub) : altGcd.Gcd;
            gcdAlt.PrevTier = cVal < altBaseModGcd.Value / 100d ? TierCalc(cVal + 0.01, altGcd.Gcd) : sub;
            gcdAlt.NextTier = TierCalc(cVal, altGcd.Gcd);
            gcdAlt.PointsPerTier = div / 130d * 1000d / altBaseModGcd.Value;
        } else {
            altBaseModGcd = null;
        }
    }

    private static (uint Ilvl, int Dmg)? cachedIlvl = null;

    public static unsafe (double AvgDamage, double NormalDamage, double CritDamage, double AvgHeal, double NormalHeal, double CritHeal) CalcExpectedOutput(UIState* uiState, JobId jobId, double det, double critMult, double critRate, double dh, double ten, in LevelModifier lvlModifier, uint? ilvlSync, IlvlSyncType ilvlSyncType) {
        try {
            var lvl = uiState->PlayerState.CurrentLevel;
            var ap = uiState->PlayerState.Attributes[(int)(jobId.IsCaster() ? Attributes.AttackMagicPotency : Attributes.AttackPower)];
            var inventoryExcelData = (ushort*)((IntPtr)InventoryManager.Instance() + EquippedWeaponDataOffset);
            if (!WeaponCacheMatchesEquipped(InventoryManager.Instance(), inventoryExcelData[WeaponEquipLevelIndex]))
                return (double.NaN, double.NaN, double.NaN, double.NaN, double.NaN, double.NaN);
            var weaponBaseDamage = /* phys/magic damage */ inventoryExcelData[jobId.IsCaster() ? WeaponMagicDamageIndex : WeaponPhysicalDamageIndex]
                                   + /* hq bonus */ inventoryExcelData[WeaponHqBonusIndex];
            if (ilvlSync != null && ( /* equip lvl */ inventoryExcelData[WeaponEquipLevelIndex] > lvl || ilvlSyncType == IlvlSyncType.Strict)) {
                if (cachedIlvl?.Ilvl != ilvlSync)
                    cachedIlvl = (ilvlSync.Value, Service.DataManager.GetExcelSheet<ItemLevel>().GetRow(ilvlSync.Value).PhysicalDamage);
                weaponBaseDamage = Math.Min(cachedIlvl.Value.Dmg, weaponBaseDamage);
            }

            var weaponDamage = Math.Floor(weaponBaseDamage + lvlModifier.Main * jobId.AttackModifier() / 1000.0) / 100.0;
            var lvlAttackModifier = jobId.UsesTenacity() ? LevelModifiers.TankAttackModifier(lvl) : LevelModifiers.AttackModifier(lvl);
            var atk = Math.Floor(100 + lvlAttackModifier * (ap - lvlModifier.Main) / lvlModifier.Main) / 100;
            var baseMultiplier = Math.Floor(100 * atk * weaponDamage);
            var withDet = Math.Floor(baseMultiplier * (1 + det));
            var withTen = Math.Floor(withDet * (1 + ten));
            var normalDamage = Math.Floor(withTen * jobId.TraitModifiers(lvl));
            var avgDamage = Math.Floor(Math.Floor(normalDamage * (1 + (critMult - 1) * critRate)) * (1 + dh * 0.25));
            var critDamage = Math.Floor(normalDamage * critMult);

            var healPot = Math.Floor(100 + LevelModifiers.HealModifier(lvl) * (ap - lvlModifier.Main) / lvlModifier.Main) / 100;
            var healBaseMultiplier = Math.Floor(100 * healPot * weaponDamage);
            var healWithDet = Math.Floor(healBaseMultiplier * (1 + det));
            var healWithTen = Math.Floor(healWithDet * (1 + ten));
            var normalHeal = Math.Floor(healWithTen * (jobId.IsCaster() ? jobId.TraitModifiers(lvl) : 1));
            var avgHeal = Math.Floor(normalHeal * (1 + (critMult - 1) * critRate));
            var critHeal = Math.Floor(normalHeal * critMult);
            return (avgDamage, normalDamage, critDamage, avgHeal, normalHeal, critHeal);
        } catch (Exception e) {
            Service.PluginLog.Warning(e, "Failed to calculate raw damage");
            return (0, 0, 0, 0, 0, 0);
        }
    }

    private static readonly HashSet<(uint, int, ushort)> reportedWeaponMismatches = new();

    /// <summary>
    /// 寫死位移的一致性守衛：快取裡的裝備等級要等於主手武器在 Item 表的 LevelEquip。
    /// 驗不了（容器取不到、沒裝武器、查無此列）就回 true＝維持原行為；只有確定對不上才回 false。
    /// </summary>
    private static unsafe bool WeaponCacheMatchesEquipped(InventoryManager* im, ushort cachedEquipLevel) {
        // 測試與 CS 解不到位址時不呼叫原生函式。
        if (im == null || InventoryManager.MemberFunctionPointers.GetInventoryContainer == null)
            return true;
        var container = im->GetInventoryContainer(InventoryType.EquippedItems);
        if (container == null || !container->IsLoaded || container->Size <= 0 || container->Items == null)
            return true;
        var itemId = container->Items[0].ItemId;
        if (itemId == 0 || Service.DataManager.GetExcelSheet<Item>().GetRowOrDefault(itemId) is not { } item)
            return true;
        if (item.LevelEquip == cachedEquipLevel)
            return true;
        if (reportedWeaponMismatches.Add((itemId, item.LevelEquip, cachedEquipLevel)))
            Service.PluginLog?.Information($"預估傷害：武器資料快取對不上（道具 {itemId} 裝備等級 {item.LevelEquip}，快取讀到 {cachedEquipLevel}；位移 {EquippedWeaponDataOffset} 可能已失效），顯示「?」");
        return false;
    }

    public static unsafe void CalcHp(UIState* uiState, JobId jobId, out double hpPerVitality, out double hpModifier) {
        var lvl = uiState->PlayerState.CurrentLevel;
        hpPerVitality = jobId.UsesTenacity() ? LevelModifiers.TankHpModifier(lvl) : LevelModifiers.HpModifier(lvl);
        hpModifier = jobId.HpModifier() / 100d;
    }

    public static unsafe Dictionary<Attributes, int> EstimateBaseStats(UIState* uiState) {
        var fd = new Dictionary<Attributes, int>();
        var foodSheet = Service.DataManager.GetExcelSheet<ItemFood>();
        foreach (var status in Service.ObjectTable.LocalPlayer!.StatusList.Where(s => s.StatusId is 48 or 49)) {
            var hq = Math.DivRem(status.Param, 10000, out var foodId);
            if (foodSheet.GetRowOrDefault((uint)foodId) is not { } food)
                return fd;
            foreach (var bonus in food.Params) {
                var val = hq == 1 ? bonus.ValueHQ : bonus.Value;
                var attribute = (Attributes)bonus.BaseParam.RowId;
                var currentStat = fd.GetValueOrDefault(attribute, uiState->PlayerState.Attributes[(int)attribute]);
                if (bonus.IsRelative) {
                    var max = hq == 1 ? bonus.MaxHQ : bonus.Max;
                    var sub = Math.Min(max, Math.Floor(currentStat - currentStat / (1 + val * 0.01)));
                    fd[attribute] = (int)(currentStat - sub);
                } else {
                    fd[attribute] = currentStat - val;
                }
            }
        }

        return fd;
    }
}
