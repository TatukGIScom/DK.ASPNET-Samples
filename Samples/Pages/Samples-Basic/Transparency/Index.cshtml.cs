/* Transparency sample - demonstrates the opacity of a raster layer, with TatukGIS Developer Kernel for
   ASP.NET Core.

   What the sample shows:
     - a new aerial photograph drawn over an older one; the list sets how much of the new one is seen
     - the project has six layers of the same photograph with Transparency 0, 20, 40, 60, 80 and 100;
       the list makes one of them active
     - the photographs are kept in a SQLite pixel store (.ttkps), read directly on Windows and through ADO.NET
       on Linux (a second project file)

   Key TatukGIS API concepts shown here:
     - TGIS_Layer.Transparency: the opacity of a layer (0 invisible, 100 opaque)
     - TGIS_ViewerWeb.Get, TGIS_Layer.Active: find a layer by name and show or hide it
     - IGIS_Service.UseViewerAsync, PreRender, PostResponse: change and draw the map in a page handler
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_Basic.Transparency
{
    /// <summary>
    /// Transparency page: a new photograph over an older one with a list of opacities.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The opacities of the list, in the order of the layers photo_0 to photo_100.
        /// </summary>
        private readonly string[] transparency = {
            "0%",
            "20%",
            "40%",
            "60%",
            "80%",
            "100%"
        };

        /// <summary>
        /// The opacities for the list of the page.
        /// </summary>
        public List<SelectListItem> TransparencyList { get; set; }

        /// <summary>
        /// The opacity shown on the map.
        /// </summary>
        public string SelectedTransparency { get; set; }

        /// <summary>
        /// The map viewer of the page.
        /// </summary>
        public TGIS_ViewerWeb GIS;

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Page handler called by the list: shows the layer of the chosen opacity and answers with the new map.
        /// </summary>
        /// <param name="gis_id">id of the viewer of the page</param>
        /// <param name="name">the opacity from the list</param>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnGetUpdateTransparency(string gis_id, string name)
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(gis_id, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: change, draw and answer inside UseViewerAsync
            return new JsonResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                SelectedTransparency = name;

                SetupTransparency(v, Array.IndexOf(transparency, name));
                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Makes one of the photo layers active, the others are hidden.
        /// </summary>
        /// <param name="GIS">the viewer</param>
        /// <param name="idx">index of the opacity in the list; an unknown value shows photo_0</param>
        private void SetupTransparency(TGIS_ViewerWeb GIS, int idx)
        {
            GIS.Get("photo_0").Active = false;
            GIS.Get("photo_20").Active = false;
            GIS.Get("photo_40").Active = false;
            GIS.Get("photo_60").Active = false;
            GIS.Get("photo_80").Active = false;
            GIS.Get("photo_100").Active = false;

            switch (idx)
            {
                case 0:
                    GIS.Get("photo_0").Active = true; break;
                case 1:
                    GIS.Get("photo_20").Active = true; break;
                case 2:
                    GIS.Get("photo_40").Active = true; break;
                case 3:
                    GIS.Get("photo_60").Active = true; break;
                case 4:
                    GIS.Get("photo_80").Active = true; break;
                case 5:
                    GIS.Get("photo_100").Active = true; break;
                default:
                    GIS.Get("photo_0").Active = true; break;
            }
        }

        /// <summary>
        /// Fills the list of opacities and prepares the viewer.
        /// </summary>
        public void OnGet()
        {
            TransparencyList = new List<SelectListItem>();
            foreach (var item in transparency)
            {
                TransparencyList.Add(new SelectListItem() { Value = item, Text = item });
            }

            GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            SelectedTransparency = transparency.LastOrDefault();
        }

        /// <summary>
        /// Opens the project (the pixel store directly on Windows, through ADO.NET on Linux).
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;
            if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Washington\photos.ttkgp"));
            else
                GIS.Open(GIS.MapContentRootPath(@"\App_Data\Washington\photos_adonet.ttkgp"));
        }
    }
}
