namespace PersonalFinanceManager.Web.Models;

// The error page shown for "not found" and other failed requests (D-84)
public class StatusPageViewModel
{
    public int Code { get; set; }
    public string Title { get; set; } = null!;
    public string Message { get; set; } = null!;

    // Shown on the "Something went wrong" page, so a reported problem can be found in the server log
    public string? RequestId { get; set; }

    public static StatusPageViewModel For(int code) => code switch
    {
        404 => new()
        {
            Code = 404,
            Title = "Page not found",
            Message = "We couldn't find this page. The address may be mistyped, or the page doesn't exist (yet)."
        },
        400 => new()
        {
            Code = 400,
            Title = "That didn't work",
            Message = "The request couldn't be processed. If you were sending a form, it may have expired: go back, refresh the page and try again."
        },
        403 => new()
        {
            Code = 403,
            Title = "No access",
            Message = "You don't have permission to open this page."
        },
        _ => new()
        {
            Code = code,
            Title = "Something went wrong",
            Message = "An unexpected error happened on our side. Please try again in a moment."
        }
    };
}
