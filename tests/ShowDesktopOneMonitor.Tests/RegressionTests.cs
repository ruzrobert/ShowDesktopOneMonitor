using System.Drawing;
using FrigoTab;
using ShowDesktopOneMonitor;
using Xunit;

namespace ShowDesktopOneMonitor.Tests;

public class ScreenResolverTests
{
    private static readonly Rectangle[] TwoScreens =
    {
        new Rectangle(0, 0, 1920, 1080),
        new Rectangle(1920, 0, 1280, 1024),
    };

    [Fact]
    public void CursorInsideSecondScreenResolvesToIt()
    {
        Assert.Equal(1, ScreenResolver.ResolveIndex(TwoScreens, new Point(2000, 100)));
    }

    [Fact]
    public void CursorOnRemovedMonitorDoesNotThrowAndFallsBackToNearest()
    {
        // Issue #22 / screenshot crash: cursor/screen state from a monitor that
        // was disconnected. Old code used Array.IndexOf and could get -1,
        // then indexed the state array with it.
        var index = ScreenResolver.ResolveIndex(TwoScreens, new Point(5000, 5000));
        Assert.InRange(index, 0, TwoScreens.Length - 1);
    }

    [Fact]
    public void StaleIndexIsClampedWhenMonitorCountShrinks()
    {
        Assert.Equal(0, ScreenResolver.ClampIndex(1, 1));
        Assert.Equal(0, ScreenResolver.ClampIndex(-1, 2));
        Assert.Equal(1, ScreenResolver.ClampIndex(99, 2));
        Assert.Equal(-1, ScreenResolver.ClampIndex(0, 0));
    }

    [Fact]
    public void EmptyScreenListReturnsMinusOneWhichCallerMustGuard()
    {
        Assert.Equal(-1, ScreenResolver.ResolveIndex(Array.Empty<Rectangle>(), new Point(0, 0)));
    }
}

public class ToggleLogicTests
{
    private static WindowSnapshot W(int handle, bool minimized) => new((IntPtr)handle, minimized);

    [Fact]
    public void FirstPressMinimizes()
    {
        Assert.Equal(ToggleAction.Minimize,
            ToggleLogic.Decide(new[] { W(1, false), W(2, false) }, null));
    }

    [Fact]
    public void SecondPressWithSameWindowsAllMinimizedRestores()
    {
        // previous holds the windows the last press minimized.
        var previous = new[] { W(1, true), W(2, true) };
        var current = new[] { W(1, true), W(2, true) };
        Assert.Equal(ToggleAction.Restore, ToggleLogic.Decide(current, previous));
    }

    [Fact]
    public void NewWindowOpenedWhileMinimizedRestoresPreviousSetOnly()
    {
        var previous = new[] { W(1, true) };
        var current = new[] { W(1, true), W(2, false) };
        Assert.Equal(ToggleAction.Restore, ToggleLogic.Decide(current, previous));
    }

    [Fact]
    public void UnminimizableWindowDoesNotBlockRestore()
    {
        // Live regression: an elevated app's window (Discord on the
        // primary monitor) ignores ShowWindow and stays visible forever.
        // Restore must be based on the windows we actually minimized.
        var previous = new[] { W(2, true) };
        var current = new[] { W(1, false), W(2, true) };
        Assert.Equal(ToggleAction.Restore, ToggleLogic.Decide(current, previous));
    }

    [Fact]
    public void PreviousWindowsAllClosedMeansMinimize()
    {
        var previous = new[] { W(1, true) };
        var current = new[] { W(2, false) };
        Assert.Equal(ToggleAction.Minimize, ToggleLogic.Decide(current, previous));
    }

    [Fact]
    public void UserManuallyRestoredOneWindowMeansMinimizeAgain()
    {
        var previous = new[] { W(1, true), W(2, true) };
        var current = new[] { W(1, true), W(2, false) };
        Assert.Equal(ToggleAction.Minimize, ToggleLogic.Decide(current, previous));
    }
}

public class WinDHookLogicTests
{
    [Fact]
    public void ShiftDAloneNeverTriggersWinD()
    {
        // Issue #20: after Win+L unlock, tracked Win state went stale and
        // plain Shift+D fired. The decision must trust only the live
        // async Win state, never remembered state.
        Assert.Equal(WinDDecision.PassThrough,
            WinDHookLogic.OnKeyDown(WinDHook.VkD, winDownAsync: false, alreadyTriggered: false));
    }

    [Fact]
    public void WinPlusDFirstPressTriggersAndSwallows()
    {
        Assert.Equal(WinDDecision.TriggerAndSwallow,
            WinDHookLogic.OnKeyDown(WinDHook.VkD, winDownAsync: true, alreadyTriggered: false));
    }

    [Fact]
    public void WinPlusDAutoRepeatIsSwallowedWithoutRetriggering()
    {
        Assert.Equal(WinDDecision.Swallow,
            WinDHookLogic.OnKeyDown(WinDHook.VkD, winDownAsync: true, alreadyTriggered: true));
    }

    [Fact]
    public void WinKeyUpIsSwallowedAfterWinDSoStartMenuDoesNotOpen()
    {
        Assert.Equal(WinDDecision.Swallow,
            WinDHookLogic.OnKeyUp(WinDHook.VkLWin, suppressWinUp: true, swallowDUp: false));
        Assert.Equal(WinDDecision.PassThrough,
            WinDHookLogic.OnKeyUp(WinDHook.VkLWin, suppressWinUp: false, swallowDUp: false));
    }

    [Fact]
    public void OtherKeysAlwaysPassThrough()
    {
        Assert.Equal(WinDDecision.PassThrough,
            WinDHookLogic.OnKeyDown(WinDHook.VkX, winDownAsync: true, alreadyTriggered: false));
    }
}

public class WindowClassifierTests
{
    [Fact]
    public void ModalOwnerDisabledByItsDialogIsStillMinimized()
    {
        // Issue #21: a window with an open modal prompt is Disabled.
        // Old classifier returned Hidden for every disabled window.
        var type = WindowClassifier.Classify(
            cloaked: false, disabled: true, visible: true, noActivate: false,
            appWindowStyle: false, toolWindowStyle: false,
            hasVisiblePopup: true, isAltTab: false);
        Assert.Equal(WindowTypeClass.AppWindow, type);
    }

    [Fact]
    public void DisabledWindowWithoutPopupStaysHidden()
    {
        var type = WindowClassifier.Classify(
            cloaked: false, disabled: true, visible: true, noActivate: false,
            appWindowStyle: true, toolWindowStyle: false,
            hasVisiblePopup: false, isAltTab: false);
        Assert.Equal(WindowTypeClass.Hidden, type);
    }

    [Fact]
    public void NormalVisibleAppWindowIsAppWindow()
    {
        var type = WindowClassifier.Classify(
            cloaked: false, disabled: false, visible: true, noActivate: false,
            appWindowStyle: true, toolWindowStyle: false,
            hasVisiblePopup: false, isAltTab: false);
        Assert.Equal(WindowTypeClass.AppWindow, type);
    }
}

public class AdminTaskTests
{
    [Fact]
    public void CreateArgumentsQuotePathWithSpacesAndUseHighestLevel()
    {
        var args = AdminTaskManager.BuildCreateArguments(
            @"C:\Program Files\Show Desktop\ShowDesktopOneMonitor.exe");
        Assert.Contains("\"C:\\Program Files\\Show Desktop\\ShowDesktopOneMonitor.exe\"", args);
        Assert.Contains(AdminTaskManager.TaskName, args);
        Assert.Contains("HIGHEST", args);
        Assert.Contains("ONLOGON", args);
    }

    [Fact]
    public void DeleteArgumentsTargetTheTaskByName()
    {
        var args = AdminTaskManager.BuildDeleteArguments();
        Assert.Contains("/Delete", args);
        Assert.Contains(AdminTaskManager.TaskName, args);
    }
}

public class SettingsStoreTests
{
    [Fact]
    public void DefaultsAreWinShiftDWithoutWinDOverride()
    {
        var settings = AppSettings.Default;
        Assert.False(settings.UseWinDOverride);
        Assert.Equal("D", settings.HotkeyKey);
        Assert.Equal((int)(KeyModifiers.Windows | KeyModifiers.Shift), settings.Modifiers);
    }

    [Fact]
    public void CorruptSettingsFileFallsBackToDefaultsInsteadOfCrashing()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        File.WriteAllText(path, "{ this is not json !!!");
        try
        {
            var settings = SettingsStore.LoadFromFile(path);
            Assert.Equal("D", settings.HotkeyKey);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void SettingsRoundTripThroughJson()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var settings = new AppSettings
            {
                HotkeyKey = "F9",
                Modifiers = (int)KeyModifiers.Alt,
                UseWinDOverride = false,
                StartWithWindows = true,
            };
            SettingsStore.SaveToFile(settings, path);
            var loaded = SettingsStore.LoadFromFile(path);
            Assert.Equal("F9", loaded.HotkeyKey);
            Assert.Equal((int)KeyModifiers.Alt, loaded.Modifiers);
            Assert.True(loaded.StartWithWindows);
        }
        finally
        {
            if (File.Exists(path)) File.Delete(path);
        }
    }

    [Fact]
    public void InvalidHotkeyFallsBackToDefaultKey()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        File.WriteAllText(path, "{\"HotkeyKey\":\"NotARealKey\",\"Modifiers\":999}");
        try
        {
            var settings = SettingsStore.LoadFromFile(path);
            Assert.Equal("D", settings.HotkeyKey);
            Assert.Equal((int)(KeyModifiers.Windows | KeyModifiers.Shift), settings.Modifiers);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
