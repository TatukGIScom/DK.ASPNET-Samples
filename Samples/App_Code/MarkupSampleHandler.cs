using System.Linq;
using System.Text.Json;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples
{
    /// <summary>
    /// Server code of the map of the Samples-Basic/Markup page (viewer tag attribute handler="markup"),
    /// registered in Startup with AddGisViewerHandler. A handler is created for each request.
    /// </summary>
    public sealed class MarkupSampleHandler : TGIS_ViewerHandler
    {
        /// <summary>
        /// A click shows the name of the county under it in the element with id County.
        /// </summary>
        public override void OnClick(TGIS_ViewerContext _context, ImageClickEventArgs _args)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            var uid = gis.Locate("counties", _args.X, _args.Y);
            gis.SetParameters("County", (uid != 0) ? gis.Field("counties", uid, "COUNTY") : "");
        }

        /// <summary>
        /// Commands of the page: GIS.Invoke("layers"), GIS.Invoke("level", 7).
        /// </summary>
        public override object OnCommand(TGIS_ViewerContext _context, string _name, JsonElement _args)
        {
            TGIS_ViewerWeb gis = _context.Viewer;
            switch (_name)
            {
                case "layers":
                    return Enumerable.Range(0, gis.Viewer.Items.Count)
                                     .Select(i => ((TGIS_Layer)gis.Viewer.Items[i]).Name)
                                     .ToArray();
                case "level":
                    if (_args.ValueKind != JsonValueKind.Number)
                        return null;
                    gis.Level = _args.GetDouble();
                    _context.Redraw = true; // the page gets the map at this level
                    return gis.ScaleAsText;
                default:
                    return null;
            }
        }
    }
}
