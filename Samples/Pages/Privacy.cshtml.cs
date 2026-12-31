using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace Samples.Pages
{
    /// <summary>
    /// Privacy page of the samples application.
    /// </summary>
    public class PrivacyModel : PageModel
    {
        /// <summary>
        /// Logger of the page (not used by the page).
        /// </summary>
        private readonly ILogger<PrivacyModel> _logger;

        /// <summary>
        /// Creates the page model.
        /// </summary>
        /// <param name="logger">logger of the page</param>
        public PrivacyModel(ILogger<PrivacyModel> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Shows the page; it has no server work.
        /// </summary>
        public void OnGet()
        {
        }
    }
}
