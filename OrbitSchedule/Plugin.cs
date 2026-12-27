using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Extensions.Registry;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using OrbitSchedule.Components;
using OrbitSchedule.Services;
using OrbitSchedule.Views;

namespace OrbitSchedule;

/// <summary>
/// 星轨课表：从 ColorOS 17 美化套件中拆分出的独立课表插件。
/// 注册三个主界面组件（星轨课表 480×46、星轨快讯 320×46、星轨百宝箱 320×46）与一个专属设置页，不修改宿主样式、不新开窗口、不弹窗。
/// 课表数据来自 ClassIsland 官方「档案」当前课表（ILessonsService + IProfileService）。
/// </summary>
[PluginEntrance]
public class Plugin : PluginBase
{
    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        try
        {
            BeautyConfig.Load();
        }
        catch
        {
            // 设置读取失败时退回默认外观
        }

        try
        {
            services.AddComponent<OrbitScheduleComponent>();
        }
        catch
        {
            // 宿主版本差异导致注册失败时保持静默
        }

        try
        {
            services.AddComponent<OrbitNewsComponent>();
            services.AddComponent<OrbitFactsComponent>();
        }
        catch
        {
            // 趣味组件注册失败不影响主课表
        }

        try
        {
            services.AddSettingsPage<OrbitScheduleSettingsPage>();
        }
        catch
        {
            // 设置页注册失败不影响组件工作
        }
    }
}