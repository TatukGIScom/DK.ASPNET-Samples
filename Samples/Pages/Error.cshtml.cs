using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace Samples.Pages
{
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    /// <summary>
    /// Error page of the samples application: shown for an error that was not handled, with the id of the request.
    /// </summary>
    public class ErrorModel : PageModel
    {
        /// <summary>
        /// The id of the request that failed, to find it in the log.
        /// </summary>
        public string RequestId { get; set; }

        /// <summary>
        /// True when the request id is known.
        /// </summary>
        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);

        /// <summary>
        /// Logger of the page (not used by the page).
        /// </summary>
        private readonly ILogger<ErrorModel> _logger;

        /// <summary>
        /// Creates the page model.
        /// </summary>
        /// <param name="logger">logger of the page</param>
        public ErrorModel(ILogger<ErrorModel> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Takes the id of the failed request from the current activity or the HTTP context.
        /// </summary>
        public void OnGet()
        {
            RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        }
    }
}
