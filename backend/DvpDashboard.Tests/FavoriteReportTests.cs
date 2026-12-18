using System.Net;
using DvpDashboard.Tests.Infrastructure;

namespace DvpDashboard.Tests;

/// <summary>Test bắt buộc v1.15 mục 17.5 #5: báo cáo yêu thích.</summary>
public sealed class FavoriteReportTests(DvpApiFactory factory) : IClassFixture<DvpApiFactory>
{
    [Fact]
    public async Task Invalid_report_ids_are_rejected_and_nothing_changes()
    {
        var (session, _) = await MeApi.NewUserAsync(factory, "yt.validate");
        using var _ = session;
        using (var ok = await session.PutAsync("/api/me/favorites", new { reportIds = new[] { "rr_units" } }))
            await Expect.Status(ok, HttpStatusCode.OK);

        object[] invalid =
        [
            new { reportIds = new[] { "khong_co" } },
            new { reportIds = new[] { "tp_summary" } },
            new { reportIds = new[] { "ov_summary" } },
            new { reportIds = new[] { "TP_MONTHLY" } },
            new { reportIds = new[] { " tp_monthly" } },
            new { reportIds = new[] { "tp_monthly " } },
            new { reportIds = new[] { "container.tp_monthly" } },
            new { reportIds = new[] { "tp_monthly", null } },
            new { reportIds = Enumerable.Repeat("tp_monthly", 51).ToArray() },
            new { reportIds = (string[]?)null },
            new { },
        ];
        foreach (var body in invalid)
        {
            using var response = await session.PutAsync("/api/me/favorites", body);
            await Expect.ValidationError(response, "reportIds");
        }
        Assert.Equal(["rr_units"], await MeApi.FavoritesAsync(session));
    }

    [Fact]
    public async Task Favorites_replace_whole_list_dedupe_keeping_first_and_stay_private()
    {
        var (a, _) = await MeApi.NewUserAsync(factory, "yt.a");
        var (b, _) = await MeApi.NewUserAsync(factory, "yt.b");
        using var sessionA = a;
        using var sessionB = b;
        Assert.Empty(await MeApi.FavoritesAsync(a));

        // 50 mục (đúng giới hạn) gồm trùng: giữ lần đầu, giữ thứ tự gửi.
        string[] sent = ["rr_units", "ov_teu", "tp_monthly", "rr_units", "op_dwell", "ov_teu", .. Enumerable.Repeat("tp_monthly", 44)];
        using (var put = await a.PutAsync("/api/me/favorites", new { reportIds = sent }))
        {
            await Expect.Status(put, HttpStatusCode.OK);
            Assert.Equal(["rr_units", "ov_teu", "tp_monthly", "op_dwell"], Json.Strings((await Json.ReadObjectAsync(put))["reportIds"]));
        }
        Assert.Equal(["rr_units", "ov_teu", "tp_monthly", "op_dwell"], await MeApi.FavoritesAsync(a));
        Assert.Empty(await MeApi.FavoritesAsync(b));

        // Đổi thứ tự và bỏ bớt: ghi thay cả danh sách. Không kiểm quyền xem khi lưu (người dùng HCNS chỉ xem Nhân sự).
        using (var reorder = await a.PutAsync("/api/me/favorites", new { reportIds = new[] { "op_dwell", "wf_headcount", "rr_units" } }))
            await Expect.Status(reorder, HttpStatusCode.OK);
        Assert.Equal(["op_dwell", "wf_headcount", "rr_units"], await MeApi.FavoritesAsync(a));

        using (var other = await b.PutAsync("/api/me/favorites", new { reportIds = new[] { "fn_revenue" } }))
            await Expect.Status(other, HttpStatusCode.OK);
        Assert.Equal(["op_dwell", "wf_headcount", "rr_units"], await MeApi.FavoritesAsync(a));

        using (var clear = await a.PutAsync("/api/me/favorites", new { reportIds = Array.Empty<string>() }))
            await Expect.Status(clear, HttpStatusCode.OK);
        Assert.Empty(await MeApi.FavoritesAsync(a));
        Assert.Equal(["fn_revenue"], await MeApi.FavoritesAsync(b));
    }

    [Fact]
    public async Task Concurrent_replaces_all_succeed_and_leave_exactly_one_of_the_sent_lists()
    {
        var (session, _) = await MeApi.NewUserAsync(factory, "yt.race");
        using var _ = session;
        string[] pool = ["tp_monthly", "tp_mix", "tp_lines", "rr_units", "rr_tonnes", "op_dwell", "ov_teu", "fn_revenue", "wf_headcount", "ov_roro_units"];
        // 10 tab cùng ghi, mỗi tab 1 danh sách khác nhau (xoay vòng, độ dài khác nhau). Không tất định: không có khoá theo tài khoản thì
        // xoá-rồi-chèn của 2 lần ghi đan vào nhau, vỡ khoá chính (500) hoặc trộn danh sách.
        var lists = Enumerable.Range(0, 10).Select(i => pool.Skip(i).Concat(pool.Take(i)).Take(3 + i % 5).ToArray()).ToList();
        for (var round = 0; round < 3; round++)
        {
            var responses = await Task.WhenAll(lists.Select(list => session.PutAsync("/api/me/favorites", new { reportIds = list })));
            try
            {
                foreach (var response in responses) await Expect.Status(response, HttpStatusCode.OK);
            }
            finally
            {
                foreach (var response in responses) response.Dispose();
            }
            var stored = await MeApi.FavoritesAsync(session);
            Assert.True(lists.Any(list => list.SequenceEqual(stored)), $"Vòng {round}: danh sách cuối không khớp lần ghi nào: {string.Join(",", stored)}");
        }
    }
}
