using DvpDashboard.Api.Auth;
using DvpDashboard.Api.Kpi;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Api.Data;

/// <summary>
/// Đọc số liệu cảng từ SQL Server (schema port). Singleton: mỗi truy vấn mở 1 context ngắn hạn từ pool, không giữ context giữa các request.
/// Danh mục nạp 1 lần lúc khởi động (<see cref="LoadCatalogAsync"/>), sau khi seed.
/// </summary>
public sealed class EfPortDataSource(IDbContextFactory<PortDbContext> factory) : IPortDataSource
{
    private sealed record Catalog(DateOnly Start, DateOnly End, int Berths, IReadOnlyList<Department> Departments);

    private Catalog? _catalog;

    private Catalog Loaded => _catalog ?? throw new InvalidOperationException("Chưa nạp danh mục số liệu cảng (PortDatabase.InitializeAsync).");

    public DateOnly DataStart => Loaded.Start;
    public DateOnly DataEnd => Loaded.End;
    public int BerthCount => Loaded.Berths;
    public IReadOnlyList<Department> Departments => Loaded.Departments;

    public async Task LoadCatalogAsync(CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        // Khoảng dữ liệu thực hiện = khoảng có số liệu cổng (mỗi ngày đúng 1 dòng). Kế hoạch có thể kéo dài hơn.
        var start = await db.GateDays.MinAsync(g => (DateOnly?)g.Date, ct);
        var end = await db.GateDays.MaxAsync(g => (DateOnly?)g.Date, ct);
        if (start is null || end is null) throw new InvalidOperationException("DB số liệu cảng chưa có dữ liệu.");
        var departments = await InOrder(db.Departments).ToListAsync(ct);
        _catalog = new Catalog(start.Value, end.Value, await db.Berths.CountAsync(ct), departments);
    }

    public Task<IReadOnlyList<VesselCall>> GetVesselCallsAsync(DateRange range, CancellationToken ct = default)
    {
        var (start, end) = (range.Start, range.End);
        return ListAsync(db => db.VesselCalls.Where(c => c.Date >= start && c.Date <= end), ct);
    }

    public Task<IReadOnlyList<CraneShift>> GetCraneShiftsAsync(DateRange range, CancellationToken ct = default)
    {
        var (start, end) = (range.Start, range.End);
        return ListAsync(db => db.CraneShifts.Where(s => s.Date >= start && s.Date <= end), ct);
    }

    public Task<IReadOnlyList<YardDay>> GetYardDaysAsync(DateRange range, CancellationToken ct = default)
    {
        var (start, end) = (range.Start, range.End);
        return ListAsync(db => db.YardDays.Where(y => y.Date >= start && y.Date <= end), ct);
    }

    public Task<IReadOnlyList<GateDay>> GetGateDaysAsync(DateRange range, CancellationToken ct = default)
    {
        var (start, end) = (range.Start, range.End);
        return ListAsync(db => db.GateDays.Where(g => g.Date >= start && g.Date <= end), ct);
    }

    public Task<IReadOnlyList<EquipmentMonth>> GetEquipmentAsync(DateRange range, CancellationToken ct = default)
    {
        var (start, end) = (range.Start, range.End);
        return ListAsync(db => db.Equipment.Where(e => e.Month >= start && e.Month <= end), ct);
    }

    public async Task<IReadOnlyList<WorkforceMonth>> GetWorkforceAsync(DateRange range, AccessScope scope, CancellationToken ct = default)
    {
        if (scope.Workforce == WorkforceScope.None) return [];
        await using var db = await factory.CreateDbContextAsync(ct);
        return await WorkforceQuery(db, range, scope).ToListAsync(ct);
    }

    /// <summary>
    /// Câu truy vấn lương theo quyền. Điều kiện phòng nằm trong SQL (WHERE DepartmentCode = @p), không lọc sau khi tải.
    /// Public để test đọc được câu SQL sinh ra.
    /// </summary>
    public static IQueryable<WorkforceMonth> WorkforceQuery(PortDbContext db, DateRange range, AccessScope scope)
    {
        var (start, end) = (range.Start, range.End);
        var query = db.Workforce.Where(w => w.Month >= start && w.Month <= end);
        var department = scope.DepartmentCode;
        query = scope.Workforce switch
        {
            WorkforceScope.All => query,
            WorkforceScope.Own => query.Where(w => w.DepartmentCode == department),
            // Không quyền: điều kiện luôn sai, phòng khi có chỗ gọi thẳng hàm này mà bỏ qua nhánh trả rỗng ở trên.
            _ => query.Where(_ => false),
        };
        return InOrder(query);
    }

    public async Task<IReadOnlyList<FinanceMonth>> GetFinanceAsync(DateRange range, CancellationToken ct = default)
    {
        var (start, end) = (range.Start, range.End);
        await using var db = await factory.CreateDbContextAsync(ct);
        var lines = await db.FinanceLines.Where(f => f.Month >= start && f.Month <= end).OrderBy(f => f.Id).ToListAsync(ct);

        // Dựng lại theo thứ tự dòng: Dictionary giữ thứ tự thêm, nên Values.Sum() cộng cùng thứ tự với bản mock.
        var months = new List<FinanceMonth>();
        foreach (var month in lines.GroupBy(l => l.Month))
        {
            var revenue = new Dictionary<string, double>();
            var cost = new Dictionary<string, double>();
            foreach (var line in month)
                (line.Kind == FinanceLine.Revenue ? revenue : cost)[line.Item] = line.Amount;
            months.Add(new FinanceMonth(month.Key, revenue, cost));
        }
        return months;
    }

    public Task<IReadOnlyList<PlanMonth>> GetPlansAsync(DateRange range, CancellationToken ct = default)
    {
        var (start, end) = (range.Start, range.End);
        return ListAsync(db => db.Plans.Where(p => p.Month >= start && p.Month <= end), ct);
    }

    private async Task<IReadOnlyList<T>> ListAsync<T>(Func<PortDbContext, IQueryable<T>> query, CancellationToken ct) where T : class
    {
        await using var db = await factory.CreateDbContextAsync(ct);
        return await InOrder(query(db)).ToListAsync(ct);
    }

    private static IQueryable<T> InOrder<T>(IQueryable<T> query) where T : class =>
        query.OrderBy(x => EF.Property<long>(x, PortDbContext.IdColumn));
}
