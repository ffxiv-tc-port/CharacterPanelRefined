using System.Globalization;
using NUnit.Framework;
using NUnit.Framework.Legacy;

namespace CharacterPanelRefined.Tests;

public class JobInfoTests {
    // 切換語系後增益名／替代 GCD 名要跟著換（實例是 static readonly，只建一次）。
    [Test]
    public void GcdNamesFollowCultureSwitch() {
        var saved = Localization.Culture;
        try {
            Localization.Culture = new CultureInfo("");
            var enMod = GcdModifier.LeyLines.Name;
            var enAlt = AlternateGcd.FireIII.Name;
            Localization.Culture = new CultureInfo("zh-Hant");
            ClassicAssert.AreEqual(Localization.Buff_LeyLines, GcdModifier.LeyLines.Name);
            ClassicAssert.AreEqual(Localization.Buff_LeyLines_Abbrev, GcdModifier.LeyLines.Abbrev);
            ClassicAssert.AreEqual(Localization.Panel_FireIII_GCD, AlternateGcd.FireIII.Name);
            ClassicAssert.AreNotEqual(enMod, GcdModifier.LeyLines.Name);
            ClassicAssert.AreNotEqual(enAlt, AlternateGcd.FireIII.Name);
        } finally {
            Localization.Culture = saved;
        }
    }
}
