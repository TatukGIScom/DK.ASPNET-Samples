using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;

namespace Samples.Pages.Samples_API_Special.Wms
{
    /// <summary>
    /// WmsAbout page: describes the WMS server of the Wms page and gives its URL.
    /// </summary>
    public class IndexModel : PageModel
    {
        /// <summary>
        /// Logger of the page (not used by the page).
        /// </summary>
        private readonly ILogger<IndexModel> _logger;

        /// <summary>
        /// Creates the page model.
        /// </summary>
        /// <param name="logger">logger of the page</param>
        public IndexModel(ILogger<IndexModel> logger)
        {
            _logger = logger;
        }

        /// <summary>
        /// Shows the page; the WMS requests go to the Wms page.
        /// </summary>
        public void OnGet()
        {

        }
    }
}
