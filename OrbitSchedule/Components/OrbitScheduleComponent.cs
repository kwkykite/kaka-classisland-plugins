using Avalonia.Layout;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using OrbitSchedule.Controls;

namespace OrbitSchedule.Components;

/// <summary>星轨课表：2 节已上 + 当前主胶囊 + 3 节未上，外圈彗星倒计时绕整张课表。</summary>
[ComponentInfo(OrbitScheduleIds.Main, "星轨课表", "Apple 美学的大字号单行课表组件：固定 480×46 紧凑一条（默认左侧 2 节已上、中间当前课程全称 + 大号倒计时、右侧 3 节未上单字简称、结尾「剩余节数」小胶囊，已上 / 未上节数可在设置中调整）；课间 / 大课间 / 午休 / 晚饭可在组件内原位横向展开今日未上课程（不弹浮层、不遮挡课件、不隐藏或挤占其他插件小组件，超长课表自动省略；可在设置中关闭），上课自动收起；自动读取官方档案当前课表、明日课表、科目缩写与自定义课间名；4 种课表外观样式、透明背景、外圈渐变彗星流光，课间准确区分 课间休息 / 大课间 / 午休 / 晚饭 / 准备上课")]
public class OrbitScheduleComponent : ComponentBase
{
    public OrbitScheduleComponent()
    {
        var control = new OrbitScheduleControl();
        Content = control;
        Width = OrbitScheduleControl.ControlWidth;
        Height = OrbitScheduleControl.ControlHeight;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        ClipToBounds = true;
    }
}

public static class OrbitScheduleIds
{
    /// <summary>独立组件 GUID（不与 ColorOS 17 美化套件中的旧组件冲突）。</summary>
    public const string Main = "9c17b3a4-1f0e-4d2a-9c4b-0c0170000101";

    /// <summary>星轨快讯（新闻轮播）。</summary>
    public const string News = "9c17b3a4-1f0e-4d2a-9c4b-0c0170000102";

    /// <summary>星轨百宝箱（冷知识轮播）。</summary>
    public const string Facts = "9c17b3a4-1f0e-4d2a-9c4b-0c0170000103";
}