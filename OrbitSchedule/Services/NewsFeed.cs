using System.Net.Http;
using System.Text.Json;
using System.Xml.Linq;

namespace OrbitSchedule.Services;

public sealed record NewsItem(string Source, string Title);

/// <summary>
/// 星轨快讯数据源：中新网即时新闻 RSS（只取标题，不展示热搜榜），做过校园友好过滤与本地缓存；
/// 断网时用内置的近期真实标题兜底，全部在后台线程执行，不阻塞主界面。
/// </summary>
public static class NewsFeed
{
    private const string FeedUrl = "https://www.chinanews.com.cn/rss/scroll-news.xml";
    private static readonly HttpClient Http = CreateClient();
    private static int _busy;
    private static readonly object _gate = new();
    private static DateTime _lastFetch = DateTime.MinValue;
    private static List<NewsItem>? _latest;

    private static readonly string[] BlockWords =
    {
        "双开", "审查", "调查", "落马", "被捕", "判刑", "死刑", "强奸", "猥亵", "凶", "杀", "伤亡",
        "袭击", "战争", "导弹", "空袭", "恐怖", "色情", "赌", "毒品", "车祸", "坠", "死亡", "遇难",
        "制裁", "抗议", "骚乱", "丑闻", "腐败", "纪委", "反腐", "冲突", "爆炸", "枪", "案", "虐",
        "暴雪预警", "地震", "台风", "洪水", "疫情", "裁员", "破产", "股", "债", "评级"
    };

    private static readonly string[] GoodWords =
    {
        "教育", "学生", "科技", "航天", "文化", "非遗", "体育", "冬奥", "大冬会", "生态", "绿色", "健康",
        "乡村", "振兴", "创新", "智能", "制造", "快递", "旅游", "博物馆", "灯会", "美育", "艺术", "阅读",
        "图书馆", "志愿", "马拉松", "高铁", "丰收", "春节", "元宵", "青少年", "校园", "科普", "传承", "历史"
    };

    private static readonly NewsItem[] Fallback =
    {
        new("中新网", "截至今年9月中国网民规模达11.34亿人"),
        new("中新网", "今年中国第2000亿件快递在内蒙古乌兰察布签收"),
        new("中新网", "第四十届西安城墙新春灯会进入开幕“倒计时”"),
        new("中新网", "6国华裔青少年“侨”见海南 开启“中国寻根之旅”"),
        new("中新网", "乘组为外籍航天员编制专业词汇表 收录术语上千个"),
        new("中新网", "大幕落下，种子发芽：昆仑山下的美育留下了什么"),
        new("中新网", "“最暖”长春冬，静待大冬会"),
        new("中新网", "从泵站群到源头绿廊：江都擦亮“江淮明珠”生态底色"),
        new("中新网", "智能制造提速多业并举 山西蹚出资源型地区转型新路"),
        new("中新网", "《两京十五日》在台带动“历史热”升温 国台办：体现传统文化吸引力")
    };

    private static HttpClient CreateClient()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(7) };
        c.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 OrbitSchedule/1.0");
        return c;
    }

    private static string CachePath()
    {
        var dir = Path.GetDirectoryName(typeof(NewsFeed).Assembly.Location) ?? AppContext.BaseDirectory;
        return Path.Combine(dir, "news_cache.json");
    }

    public static List<NewsItem> LoadCached()
    {
        try
        {
            var p = CachePath();
            if (File.Exists(p))
            {
                var list = JsonSerializer.Deserialize<List<NewsItem>>(File.ReadAllText(p));
                if (list is { Count: > 0 })
                {
                    return list;
                }
            }
        }
        catch
        {
            // 缓存损坏时用内置兜底
        }

        return new List<NewsItem>(Fallback);
    }

    /// <summary>后台刷新新闻；最快 5 分钟一次，结果回到 UI 线程回调。force 供轮播自身的 5 分钟定时器到点后跳过边界抖动。</summary>
    public static void Refresh(Action<List<NewsItem>> onLoaded, bool force = false)
    {
        List<NewsItem>? recent = null;
        lock (_gate)
        {
            if (!force && (DateTime.Now - _lastFetch).TotalMinutes < 5 && _latest != null)
            {
                recent = _latest;
            }
        }

        if (recent != null)
        {
            onLoaded(recent);
            return;
        }

        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        Task.Run(async () =>
        {
            try
            {
                var xml = await Http.GetStringAsync(FeedUrl).ConfigureAwait(false);
                var list = Parse(xml);
                if (list.Count > 0)
                {
                    lock (_gate)
                    {
                        _latest = list;
                        _lastFetch = DateTime.Now;
                    }

                    try
                    {
                        // 先写临时文件再原子替换，避免断电 / 强退时把缓存写成半截 JSON
                        var path = CachePath();
                        var tmp = path + ".tmp";
                        File.WriteAllText(tmp, JsonSerializer.Serialize(list));
                        File.Move(tmp, path, true);
                    }
                    catch
                    {
                        // 写缓存失败不影响显示
                    }

                    onLoaded(list);
                }
            }
            catch
            {
                // 断网或超时保留缓存 / 兜底标题
            }
            finally
            {
                Interlocked.Exchange(ref _busy, 0);
            }
        });
    }

    private static List<NewsItem> Parse(string xml)
    {
        var scored = new List<(int Score, NewsItem Item)>();
        var doc = XDocument.Parse(xml);
        foreach (var it in doc.Descendants("item"))
        {
            var title = it.Element("title")?.Value?.Trim() ?? "";
            title = title.Replace("\r", "").Replace("\n", " ").Trim();
            if (title.Length < 8 || title.Length > 30)
            {
                continue;
            }

            var blocked = false;
            foreach (var w in BlockWords)
            {
                if (title.Contains(w, StringComparison.Ordinal))
                {
                    blocked = true;
                    break;
                }
            }

            if (blocked)
            {
                continue;
            }

            var score = 1;
            foreach (var w in GoodWords)
            {
                if (title.Contains(w, StringComparison.Ordinal))
                {
                    score += 4;
                }
            }

            scored.Add((score, new NewsItem("中新网", title)));
        }

        return scored
            .OrderByDescending(x => x.Score)
            .Select(x => x.Item)
            .Distinct()
            .Take(12)
            .ToList();
    }
}
