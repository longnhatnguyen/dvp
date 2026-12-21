using DvpDashboard.Api.Modules.Shared;

namespace DvpDashboard.Api.Modules.Identity.Public;

public static class PermissionFilter
{
    /// <summary>Chặn endpoint quản trị khi người gọi không có ít nhất 1 trong các quyền: 403 forbidden.</summary>
    public static TBuilder RequirePermission<TBuilder>(this TBuilder builder, params string[] anyOf)
        where TBuilder : IEndpointConventionBuilder =>
        builder.AddEndpointFilter(async (ctx, next) =>
            anyOf.Any(p => ctx.HttpContext.User.HasClaim(AppClaims.Permission, p))
                ? await next(ctx)
                : ApiProblem.Forbidden());
}
