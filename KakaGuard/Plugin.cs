using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using KakaGuard.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace KakaGuard;

/// <summary>卡卡守护：ClassIsland 运行时加固插件（写锁重试 + 内存看门狗前置 GC + 轻量后台守护）。</summary>
[PluginEntrance]
public class Plugin : PluginBase
{
    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        try { HostHardening.Install(); } catch { }
        try { services.AddHostedService<KakaMemoryKeeper>(); } catch { }
    }
}
