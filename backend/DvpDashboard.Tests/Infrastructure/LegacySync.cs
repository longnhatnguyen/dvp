using System.Globalization;
using DvpDashboard.Api.Modules.Ingestion.Data;
using DvpDashboard.Api.Modules.Ingestion.Tos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace DvpDashboard.Tests.Infrastructure;

/// <summary>
/// Trạng thái DB đã đồng bộ bằng bản trước v1.14: có lần đồng bộ thành công và số đã gom, nhưng chưa có bản chép thô
/// (<c>tos.*</c> trống). Ghi thẳng vào DB của API.
/// </summary>
public static class LegacySync
{
    public static async Task SeedAsync(DvpApiFactory factory, string from, string to, params ContainerDaily[] containers)
    {
        var dbFactory = factory.Services.GetRequiredService<IDbContextFactory<PortDbContext>>();
        await using var db = await dbFactory.CreateDbContextAsync();
        var finished = DateTime.UtcNow.AddDays(-1);
        db.SyncRuns.Add(new SyncRun
        {
            StartedAtUtc = finished.AddMinutes(-1), FinishedAtUtc = finished, From = Day(from), To = Day(to),
            Status = SyncRun.Succeeded, RequestedBy = "legacy",
        });
        db.ContainerDaily.AddRange(containers);
        await db.SaveChangesAsync();
    }

    /// <summary>1 dòng số container đã gom (hàng, hãng MSC).</summary>
    public static ContainerDaily Containers(string day, string shipKey, string jobType, string cargoClass, string size, int boxes, int teu)
    {
        var date = Day(day);
        return new ContainerDaily
        {
            WorkDate = date, WorkMonth = new DateOnly(date.Year, date.Month, 1), ShipKey = shipKey, Operator = "MSC", JobType = jobType,
            CargoClass = cargoClass, FullEmpty = "F", Size = size, Boxes = boxes, Teu = teu,
        };
    }

    private static DateOnly Day(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);
}
