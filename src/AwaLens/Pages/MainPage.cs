using System;
using AwAUI.UI;

namespace AwaLens.Pages;

/// <summary>
/// 宿主页面：持有长生命周期的 <see cref="LensStore"/>，挂载时绑定平台首选项，
/// 再把状态仓库交给声明式的 <see cref="MainView"/>。Desktop 与 Browser 共用。
/// </summary>
public sealed class MainPage : Component
{
    public string PlatformLabel { get; set; } = "Desktop";

    LensStore? _store;

    protected override Node Build()
    {
        _store ??= new LensStore();
        return new MainView { Store = _store, PlatformLabel = PlatformLabel };
    }

    protected override void OnMount()
    {
        base.OnMount();
        _store ??= new LensStore();
        _store.AttachPreferences(Platform?.Preferences);
    }

    protected override void OnUnmount()
    {
        _store?.Dispose();
        _store = null;
        base.OnUnmount();
    }
}
