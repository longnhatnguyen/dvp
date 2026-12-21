using System.Reflection;
using System.Reflection.Emit;
using Microsoft.EntityFrameworkCore;

namespace DvpDashboard.Tests;

/// <summary>
/// Ranh giới modular monolith (plans/261221-1700-modular-monolith). Module = namespace <c>DvpDashboard.Api.Modules.&lt;Tên&gt;</c>.
/// Module khác chỉ được dùng <c>Modules.&lt;Tên&gt;.Public</c>; <c>Shared</c> ai cũng dùng được và không dùng module nào.
/// Tham chiếu đọc bằng reflection: chữ ký (base, interface, field, property, tham số, kiểu trả về, attribute) và thân hàm (token IL),
/// kể cả lambda/async state machine (là kiểu lồng, cùng namespace với kiểu chứa). Không thêm gói NuGet.
/// </summary>
public class ArchitectureTests
{
    private const string Root = "DvpDashboard.Api.Modules.";
    private static readonly Assembly Api = typeof(Program).Assembly;

    /// <summary>
    /// Module được dùng DbContext của module khác. Mỗi dòng phải có lý do; thêm dòng = quyết định kiến trúc, cần duyệt.
    /// PortDbContext thuộc Ingestion. Reporting không có dòng nào: đọc số qua Ingestion.Public.SyncedFactSource.
    /// </summary>
    private static readonly (string Module, string DbContext, string Why)[] DbContextExceptions =
    [
        ("Operations", "DvpDashboard.Api.Modules.Ingestion.Data.PortDbContext",
            "Ghi port.OpsTargets (kế hoạch/định mức). Bảng thuộc Operations nhưng nằm trong PortDbContext chung migration."),
        ("Identity", "DvpDashboard.Api.Modules.Ingestion.Data.PortDbContext",
            "Quản trị phòng ban ghi port.Departments (danh mục dùng chung với Reporting qua DepartmentCatalog)."),
    ];

    private static string? ModuleOf(Type t) =>
        t.Namespace is { } ns && ns.StartsWith(Root, StringComparison.Ordinal) ? ns[Root.Length..].Split('.')[0] : null;

    private static bool IsPublicApi(Type t, string module) =>
        module == "Shared" || (t.Namespace ?? "").StartsWith($"{Root}{module}.Public", StringComparison.Ordinal);

    private static List<(string From, Type Source, Type Target)> CrossModuleReferences() =>
        Api.GetTypes()
            .Select(t => (Type: t, Module: ModuleOf(t)))
            .Where(x => x.Module is not null)
            .SelectMany(x => ReferencedTypes(x.Type)
                .Where(r => ModuleOf(r) is { } m && m != x.Module)
                .Select(r => (x.Module!, Outermost(x.Type), r)))
            .Distinct()
            .ToList();

    /// <summary>Lambda, async state machine là kiểu lồng do trình biên dịch sinh: báo theo kiểu chứa cho dễ đọc.</summary>
    private static Type Outermost(Type t) => t.DeclaringType is { } d ? Outermost(d) : t;

    [Fact]
    public void Modules_only_use_public_api_of_other_modules()
    {
        var violations = CrossModuleReferences()
            .Where(r => !typeof(DbContext).IsAssignableFrom(r.Target)) // DbContext: luật riêng ở test dưới
            .Where(r => !IsPublicApi(r.Target, ModuleOf(r.Target)!))
            .Select(r => $"{r.From}: {r.Source.FullName} -> {r.Target.FullName}")
            .Distinct().Order().ToList();

        Assert.True(violations.Count == 0, "Dùng kiểu không thuộc Public của module khác:\n" + string.Join("\n", violations));
    }

    [Fact]
    public void Modules_do_not_use_another_modules_DbContext_except_listed()
    {
        var used = CrossModuleReferences()
            .Where(r => typeof(DbContext).IsAssignableFrom(r.Target))
            .Select(r => (r.From, Target: r.Target.FullName!))
            .Distinct().ToList();
        var violations = used
            .Where(u => !DbContextExceptions.Any(e => e.Module == u.From && e.DbContext == u.Target))
            .Select(u => $"{u.From} -> {u.Target}").Order().ToList();

        Assert.True(violations.Count == 0, "Dùng DbContext của module khác:\n" + string.Join("\n", violations));
        // Ngoại lệ không còn dùng thì xoá đi, để danh sách luôn đúng hiện trạng.
        var stale = DbContextExceptions.Where(e => !used.Contains((e.Module, e.DbContext))).Select(e => $"{e.Module} -> {e.DbContext}").ToList();
        Assert.True(stale.Count == 0, "Ngoại lệ DbContext không còn dùng:\n" + string.Join("\n", stale));
    }

    [Fact]
    public void Shared_does_not_depend_on_any_module()
    {
        var violations = CrossModuleReferences().Where(r => r.From == "Shared")
            .Select(r => $"{r.Source.FullName} -> {r.Target.FullName}").Distinct().Order().ToList();
        Assert.True(violations.Count == 0, "Shared dùng module:\n" + string.Join("\n", violations));
    }

    /// <summary>Chống test rỗng: bộ đọc IL phải thấy được tham chiếu đã biết chắc có (trong thân lambda và qua chữ ký).</summary>
    [Fact]
    public void Scanner_sees_known_cross_module_references()
    {
        var refs = CrossModuleReferences();
        Assert.Contains(refs, r => r.From == "Reporting" && r.Target.Name == "AccessScope");
        Assert.Contains(refs, r => r.From == "Reporting" && r.Target.Name == "SyncedFactSource");
        Assert.Contains(refs, r => r.From == "Operations" && r.Target.Name == "PortDbContext");
        Assert.All(new[] { "Identity", "Ingestion", "Reporting", "Operations", "Gate", "Shared" },
            m => Assert.Contains(Api.GetTypes(), t => ModuleOf(t) == m && t.Name == m + "Module"));
    }

    // ---- Đọc tham chiếu ----

    private const BindingFlags All =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

    private static IEnumerable<Type> ReferencedTypes(Type t)
    {
        var found = new HashSet<Type>();
        void Add(Type? x)
        {
            if (x is null) return;
            if (x.HasElementType) { Add(x.GetElementType()); return; }
            if (x.IsGenericParameter) return;
            if (x.IsGenericType && !x.IsGenericTypeDefinition)
            {
                foreach (var a in x.GetGenericArguments()) Add(a);
                x = x.GetGenericTypeDefinition();
            }
            if (found.Add(x)) Add(x.DeclaringType);
        }
        void AddAttributes(IEnumerable<CustomAttributeData> attrs)
        {
            foreach (var a in attrs)
            {
                Add(a.AttributeType);
                foreach (var arg in a.ConstructorArguments) if (arg.Value is Type v) Add(v);
            }
        }

        Add(t.BaseType);
        foreach (var i in t.GetInterfaces()) Add(i);
        AddAttributes(t.CustomAttributes);
        foreach (var f in t.GetFields(All)) { Add(f.FieldType); AddAttributes(f.CustomAttributes); }
        foreach (var p in t.GetProperties(All)) { Add(p.PropertyType); AddAttributes(p.CustomAttributes); }
        foreach (var e in t.GetEvents(All)) Add(e.EventHandlerType);
        foreach (var m in t.GetMethods(All).Cast<MethodBase>().Concat(t.GetConstructors(All)))
        {
            if (m is MethodInfo mi) Add(mi.ReturnType);
            foreach (var p in m.GetParameters()) Add(p.ParameterType);
            AddAttributes(m.CustomAttributes);
            foreach (var x in IlReferences(m)) Add(x);
        }
        return found;
    }

    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value);

    private static IEnumerable<Type> IlReferences(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null) yield break;
        var typeArgs = method.DeclaringType is { IsGenericType: true } dt ? dt.GetGenericArguments() : null;
        var methodArgs = method.IsGenericMethod ? method.GetGenericArguments() : null;
        var pos = 0;
        while (pos < il.Length)
        {
            short value = il[pos++];
            if (value == 0xFE) value = (short)(0xFE00 | il[pos++]);
            var op = OpCodesByValue[value];
            switch (op.OperandType)
            {
                case OperandType.InlineNone: break;
                case OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar: pos += 1; break;
                case OperandType.InlineVar: pos += 2; break;
                case OperandType.InlineI8 or OperandType.InlineR: pos += 8; break;
                case OperandType.InlineSwitch: pos += 4 + 4 * BitConverter.ToInt32(il, pos); break;
                case OperandType.InlineMethod or OperandType.InlineField or OperandType.InlineType or OperandType.InlineTok:
                {
                    var token = BitConverter.ToInt32(il, pos);
                    pos += 4;
                    MemberInfo? member = null;
                    try { member = method.Module.ResolveMember(token, typeArgs, methodArgs); }
                    catch (ArgumentException) { } // token từ ngữ cảnh generic không giải được: bỏ qua, không phải tham chiếu kiểu của app
                    switch (member)
                    {
                        case Type type: yield return type; break;
                        case MethodBase called:
                            if (called.DeclaringType is { } d) yield return d;
                            if (called is MethodInfo { IsGenericMethod: true } g)
                                foreach (var a in g.GetGenericArguments()) yield return a;
                            break;
                        case FieldInfo field:
                            if (field.DeclaringType is { } fd) yield return fd;
                            yield return field.FieldType;
                            break;
                    }
                    break;
                }
                default: pos += 4; break; // InlineI, InlineBrTarget, InlineString, InlineSig, ShortInlineR
            }
        }
    }
}
