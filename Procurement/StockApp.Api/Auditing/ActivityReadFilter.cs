using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;

namespace StockApp.Api.Auditing
{
    /// <summary>Put on a controller or action that must NOT be recorded as a "Read" (e.g. the activity log itself).</summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public sealed class SkipActivityLogAttribute : Attribute;

    /// <summary>
    /// Logs a "Read" when someone opens ONE record (get-by-id) or downloads a picture (get-image).
    /// Lists, searches and dropdown lookups (search, get-all, ...) are not logged: they would flood the log.
    /// </summary>
    public sealed class ActivityReadFilter(IActivityLogger activity) : IAsyncActionFilter
    {
        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var executed = await next();

            var request = context.HttpContext.Request;
            if (!HttpMethods.IsGet(request.Method)) return;
            if (executed.Exception is not null && !executed.ExceptionHandled) return;
            if (executed.Result is IStatusCodeActionResult { StatusCode: >= 400 }) return;
            if (context.ActionDescriptor.EndpointMetadata.OfType<SkipActivityLogAttribute>().Any()) return;
            if (context.ActionDescriptor is not ControllerActionDescriptor action) return;

            var template = action.AttributeRouteInfo?.Template ?? "";
            var isRecord = template.Contains("/get-by-id/", StringComparison.OrdinalIgnoreCase);
            var isPicture = template.Contains("/get-image/", StringComparison.OrdinalIgnoreCase);
            if (!isRecord && !isPicture) return;

            var entity = Singular(action.ControllerName);
            var id = context.RouteData.Values["id"]?.ToString() ?? "";

            await activity.LogAsync("Read", entity, id,
                isPicture ? $"Download picture of {entity} #{id}" : $"Read {entity} #{id}");
        }

        // Items -> Item, Categories -> Category, Warehouses -> Warehouse
        private static string Singular(string controller) =>
            controller.EndsWith("ies", StringComparison.Ordinal) ? controller[..^3] + "y"
            : controller.EndsWith('s') ? controller[..^1]
            : controller;
    }
}