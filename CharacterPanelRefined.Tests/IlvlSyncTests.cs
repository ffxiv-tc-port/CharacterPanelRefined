using System;
using Dalamud.Game;
using Moq;
using NUnit.Framework;
using NUnit.Framework.Legacy;

namespace CharacterPanelRefined.Tests;

public class IlvlSyncTests {
    // 特徵碼找不到（改版）時只停用品級同步偵測，不讓插件載入失敗。
    [Test]
    public void InitializeWithUnmatchedSignaturesDoesNotThrow() {
        var scanner = new Mock<ISigScanner>(MockBehavior.Loose).Object;

        Assert.DoesNotThrow(() => IlvlSync.Initialize(scanner));
        ClassicAssert.IsNotNull(IlvlSync.DisabledReason);
    }

    [Test]
    public void DeriveOnGarbageTextStillRejects() {
        var text = new byte[256];
        Assert.Throws<InvalidOperationException>(() => IlvlSync.Derive(text, 0, 64));
    }
}
