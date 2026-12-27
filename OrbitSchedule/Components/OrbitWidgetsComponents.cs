using Avalonia.Layout;
using Avalonia.Threading;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using OrbitSchedule.Controls;
using OrbitSchedule.Services;

namespace OrbitSchedule.Components;

/// <summary>星轨快讯：轮播真实新闻标题（中新网 RSS，本地缓存 + 断网兜底），底部带粗亮流光进度条，不占额外一行高度。</summary>
[ComponentInfo(OrbitScheduleIds.News, "星轨快讯", "320×46 大字号单行新闻轮播小组件：展示真实热门新闻标题（非热搜榜），每 6 秒带回弹平滑轮播一条，切换带镜面高光，左侧分类胶囊、右侧页码、底部粗亮流光进度条；后台自动刷新并本地缓存，断网也能用；不弹窗、不占额外屏幕。")]
public class OrbitNewsComponent : ComponentBase
{
    public OrbitNewsComponent()
    {
        var control = new NewsCarouselControl();
        Content = control;
        Width = InfoCarouselControl.ControlWidth;
        Height = InfoCarouselControl.ControlHeight;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        ClipToBounds = true;
    }
}

/// <summary>星轨百宝箱：冷知识 + 学习锦囊 + 历史上的今天 + 每日一签，多标签轮播。</summary>
[ComponentInfo(OrbitScheduleIds.Facts, "星轨百宝箱", "320×46 大字号单行趣味知识轮播小组件：内置 40+ 条冷知识、学习锦囊、历史上的今天与每日一签，分类胶囊自动切换，带回弹平滑轮播、镜面高光与底部粗亮流光进度条；纯本地内容零网络零负担，不弹窗、不占额外屏幕。")]
public class OrbitFactsComponent : ComponentBase
{
    public OrbitFactsComponent()
    {
        var control = new FactsCarouselControl();
        Content = control;
        Width = InfoCarouselControl.ControlWidth;
        Height = InfoCarouselControl.ControlHeight;
        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        ClipToBounds = true;
    }
}

public sealed class NewsCarouselControl : InfoCarouselControl
{
    // 略小于 5 分钟作为门槛：定时器 60 秒一跳，到第 5 跳时可能与 NewsFeed 的 5 分钟检查差几毫秒，
    // 留 3 秒余量避免「刚不到 5 分钟 → 只返回旧列表 → 再等 5 分钟」变成 10 分钟才刷新。
    private const double RefreshGateMinutes = 4.95;
    private static DateTime _lastRefresh = DateTime.MinValue;
    private DispatcherTimer? _refreshTimer;

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // 主界面可能连续多天不重启：挂载期间每分钟检查一次，超过 5 分钟就静默拉取新标题（不阻塞 UI 线程）
        if (_refreshTimer == null)
        {
            _refreshTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(60) };
            _refreshTimer.Tick += (_, _) =>
            {
                try
                {
                    if ((DateTime.Now - _lastRefresh).TotalMinutes >= RefreshGateMinutes)
                    {
                        LoadItems();
                    }
                }
                catch
                {
                    // 单次刷新失败不影响轮播与下一次重试
                }
            };
        }

        _refreshTimer.Start();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        _refreshTimer?.Stop();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void LoadItems()
    {
        if (Items.Count == 0)
        {
            var cached = NewsFeed.LoadCached();
            SetItems(cached.Select(n => new InfoItem("快讯", n.Title)).ToList());
        }

        if ((DateTime.Now - _lastRefresh).TotalMinutes < RefreshGateMinutes)
        {
            return;
        }

        _lastRefresh = DateTime.Now;
        NewsFeed.Refresh(list =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (list.Count > 0)
                {
                    SetItems(list.Select(n => new InfoItem("快讯", n.Title)).ToList());
                }
            });
        }, force: true);
    }
}

public sealed class FactsCarouselControl : InfoCarouselControl
{
    protected override void LoadItems()
    {
        SetItems(Facts.Data.Select(x => new InfoItem(x.Tag, x.Text)).ToList());
    }
}

/// <summary>40+ 条校园友好趣味内容（短句，单行大字能完整展示）。</summary>
internal static class Facts
{
    public static readonly InfoItem[] Data =
    {
        new("冷知识", "蜂蜜几乎不会变质，古埃及墓葬里出土的蜂蜜仍可食用"),
        new("冷知识", "长颈鹿的睡眠时间很短，一天通常只睡约 20 分钟到 2 小时"),
        new("冷知识", "香蕉在植物学上属于浆果，而草莓其实不是真正的浆果"),
        new("冷知识", "人体骨骼大约在 25 岁前后才完全停止生长与定型"),
        new("冷知识", "章鱼有 3 颗心脏，血液因含铜离子而呈淡蓝色"),
        new("冷知识", "月亮正在以每年约 3.8 厘米的速度缓缓远离地球"),
        new("冷知识", "一张纸对折 42 次，厚度就能超过地球到月球的距离"),
        new("冷知识", "企鹅的膝盖藏在羽毛下面，走起路来其实一直在屈膝"),
        new("学习", "背单词后 10 分钟、1 天、3 天各复习一次，记得更牢"),
        new("学习", "番茄工作法：专注 25 分钟，再休息 5 分钟，效率更高"),
        new("学习", "睡前回想当天学过的 3 个知识点，记忆巩固效果更好"),
        new("学习", "做题先圈关键词，再动笔，能减少一半粗心失误"),
        new("学习", "把错题讲给别人听一遍，是检验自己真懂没懂的好办法"),
        new("学习", "连续学习 45 分钟后起身远眺 2 分钟，眼睛和大脑都更清醒"),
        new("学习", "先做最重要的一件事，再处理简单的，拖延会少很多"),
        new("学习", "笔记用三种颜色就够：黑笔正文、蓝笔补充、红笔易错"),
        new("历史", "1947 年 12 月 23 日，贝尔实验室首次演示晶体管"),
        new("历史", "1866 年，诺贝尔成功研制出安全炸药，改变了工程爆破"),
        new("历史", "1903 年 12 月 17 日，莱特兄弟完成人类首次动力飞行"),
        new("历史", "1969 年，人类首次登上月球，留下著名的月面脚印"),
        new("历史", "1895 年，伦琴发现 X 射线，后来获得首届诺贝尔物理学奖"),
        new("历史", "1957 年，人类第一颗人造卫星“斯普特尼克 1 号”升空"),
        new("天文", "太阳光到达地球大约需要 8 分 20 秒"),
        new("天文", "木星是太阳系里自转最快的行星，一天不到 10 小时"),
        new("天文", "北极星并不是永远不变，地球自转轴缓慢摆动会更换北极星"),
        new("天文", "金星上的一天比它的一年还长，而且太阳从西边升起"),
        new("地理", "珠穆朗玛峰仍在缓慢长高，每年大约上升几毫米"),
        new("地理", "我国共有 56 个民族，汉语是世界上使用人数最多的语言"),
        new("地理", "死海因盐度极高，人能轻松漂浮在水面上看书"),
        new("地理", "长江全长约 6300 公里，是我国第一长河"),
        new("语文", "“推敲”一词来自贾岛与韩愈讨论“僧敲月下门”的故事"),
        new("语文", "《西游记》里的孙悟空原型之一，源自印度神猴哈奴曼的传说"),
        new("语文", "古人说的“弱冠”指男子 20 岁，“豆蔻”指女子十三四岁"),
        new("语文", "标点符号里的问号、叹号并不是自古就有，近代才逐步规范"),
        new("心理", "深呼吸 4 秒、屏息 4 秒、呼气 6 秒，能帮助紧张时快速平静"),
        new("心理", "写下三件今天值得感谢的小事，坚持一周心情会明显变好"),
        new("心理", "大脑在适度紧张时最专注，过度焦虑时先停 1 分钟再继续"),
        new("心理", "把大目标拆成 10 分钟能完成的小步骤，行动会容易得多"),
        new("签语", "星光不问赶路人，时光不负有心人。"),
        new("签语", "把每一件简单的事做好，就是不简单。"),
        new("签语", "慢慢来，比较快；稳稳走，才走得远。"),
        new("签语", "今天多学一点点，明天就多一分从容。"),
        new("签语", "与其担心未来，不如把今天过得踏实。")
    };
}
