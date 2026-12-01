using Microsoft.Data.SqlClient;

namespace DukeERP.Api.Common;

public sealed class SqlRequestCancellationMiddleware(RequestDelegate next)
{
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        try
        {
            await next(context);
        }
        catch (Exception exception) when (IsRequestCancellation(exception, context.RequestAborted))
        {
            // The client has disconnected, so there is no response body to send.
            if (!context.Response.HasStarted)
            {
                context.Response.StatusCode = StatusCodes.Status499ClientClosedRequest;
            }
        }
    }

    public static bool IsRequestCancellation(Exception exception, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(exception);

        // Dapper/SqlClient can report the same cancellation through either type.
        return cancellationToken.IsCancellationRequested &&
            (exception is OperationCanceledException ||
                exception is SqlException sqlException &&
                sqlException.Errors.Cast<SqlError>().All(error =>
                    error.Number == 0 && error.Class == 11 && error.State == 0));
    }
}
