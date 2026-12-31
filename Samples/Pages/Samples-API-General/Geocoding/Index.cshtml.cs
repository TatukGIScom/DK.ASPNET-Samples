/* Geocoding sample - demonstrates finding addresses and routes on a street network, with TatukGIS Developer
   Kernel for ASP.NET Core.

   What the sample shows:
     - streets of a part of California from the US Census TIGER data, with address ranges on both sides
     - "Find Address": finds an address typed as house number and street name and marks it on the map
     - "Find Route": finds the shortest route between two addresses, draws it in red and lists its turns
     - two lists set the preference of main roads and local roads for the route
     - the geocoder and the router of each user are kept in the user's viewer (ViewState)

   Key TatukGIS API concepts shown here:
     - TGIS_Geocoding: Parse, Query, Point, Uid and the fields of the address ranges (LFrom, LTo, RFrom, RTo)
     - TGIS_ShortestPath: LoadTheData, StartPos, StopPos, UpdateTheData, Items, CostModifiers, LinkTypeEvent
     - TGIS_LayerVector: an in-memory layer for the route
*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using TatukGIS.NDK;
using TatukGIS.NDK.ASPNET.Components;
using TatukGIS.NDK.ASPNET.Services;

namespace Samples.Pages.Samples_API_General.Geocoding
{
    /// <summary>
    /// An item of the road preference lists.
    /// </summary>
    public class Preference
    {
        /// <summary>
        /// The text of the item.
        /// </summary>
        public string Text;
        /// <summary>
        /// The value of the item, 1 (low) to 11 (high).
        /// </summary>
        public int Value;
    }

    /// <summary>
    /// Geocoding page: streets of California with address and route search.
    /// </summary>
    public class IndexModel : PageModel
    {
        private readonly IGIS_Service _gisService;

        /// <summary>
        /// The operation of the form: "Find Address" or "Find Route".
        /// </summary>
        [BindProperty]
        public string RouteOperation { get; set; }

        /// <summary>
        /// The address to find, or the start of the route.
        /// </summary>
        [BindProperty]
        public string FromAddress { get; set; }

        /// <summary>
        /// The end of the route.
        /// </summary>
        [BindProperty]
        public string ToAddress { get; set; }

        /// <summary>
        /// The preference of main roads for the route, 1-11.
        /// </summary>
        [BindProperty]
        public int MainRoadPreference { get; set; }

        /// <summary>
        /// The items of the road preference lists.
        /// </summary>
        public Preference[] Preferences = new Preference[] {
            new Preference { Text = "low", Value = 1 },
            new Preference { Text = "middle", Value = 6 },
            new Preference { Text = "high", Value = 11 }
        };

        /// <summary>
        /// The preference of local roads for the route, 1-11.
        /// </summary>
        [BindProperty]
        public int LocalRoadPreference { get; set; }

        /// <summary>
        /// The turns of the found route, sent to the page.
        /// </summary>
        public List<string> RouteTable;

        // the geocoder and the router work on the streets layer of one user's map: they are kept in its viewer
        // (ViewState); static fields would be shared by all users
        /// <summary>
        /// The geocoder of the user of a viewer.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the geocoder kept in the ViewState of the viewer, null before Load</returns>
        private static TGIS_Geocoding Geocoder(TGIS_ViewerWeb _gis) => _gis.ViewState["geocoding"] as TGIS_Geocoding;

        /// <summary>
        /// The router of the user of a viewer.
        /// </summary>
        /// <param name="_gis">the viewer</param>
        /// <returns>the router kept in the ViewState of the viewer, null before Load</returns>
        private static TGIS_ShortestPath Router(TGIS_ViewerWeb _gis) => _gis.ViewState["route"] as TGIS_ShortestPath;

        /// <summary>
        /// The id of the viewer of the page, posted back by the form.
        /// </summary>
        [BindProperty]
        public string GISId { get; set; }

        /// <summary>
        /// Creates the page model with the DK service.
        /// </summary>
        /// <param name="gisService">DK service that keeps the viewers</param>
        public IndexModel(IGIS_Service gisService)
        {
            _gisService = gisService;
        }

        /// <summary>
        /// Prepares the viewer and the values of the form at the start.
        /// </summary>
        public void OnGet()
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl("GIS");
            GIS.Clear();
            GIS.Load += GIS_Load;
            GISId = GIS.Id;

            FromAddress = "Chrys 1345";
            ToAddress = "wash";
            RouteOperation = "Find Address";
            MainRoadPreference = 11;
            LocalRoadPreference = 1;
        }

        /// <summary>
        /// Form handler: finds the address or the route and sends the found addresses and the turns to the page.
        /// </summary>
        /// <returns>the answer of the viewer, or NotFound when the server no longer has the viewer</returns>
        public async Task<IActionResult> OnPost()
        {
            TGIS_ViewerWeb GIS = _gisService.ViewerControl(GISId, false);
            if (GIS == null)
                return NotFound(); // the server no longer has the viewer: the page loads again

            // one request at a time works with a viewer: search, draw and answer inside UseViewerAsync
            return new OkObjectResult(await _gisService.UseViewerAsync(GIS, v =>
            {
                if (RouteOperation == "Find Address")
                    FromAddress = FindAddress(v, FromAddress);
                else if (RouteOperation == "Find Route")
                    (FromAddress, ToAddress) = FindRoute(v, FromAddress, ToAddress);

                v.Update();
                v.SetParameters("FromAddress", FromAddress);
                v.SetParameters("ToAddress", ToAddress);
                if (RouteTable != null)
                    v.SetParameters("RouteTable", JsonSerializer.Serialize(RouteTable));

                v.PreRender(EventArgs.Empty);
                return v.PostResponse();
            }, HttpContext));
        }

        /// <summary>
        /// Opens the project, adds the route layer and creates the geocoder and the router on the streets layer.
        /// </summary>
        /// <param name="sender">the viewer</param>
        /// <param name="e">not used</param>
        private static void GIS_Load(object sender, EventArgs e)
        {
            TGIS_ViewerWeb GIS = (TGIS_ViewerWeb)sender;

            GIS.Open(GIS.MapContentRootPath(@"\App_Data\California\California.ttkgp"));

            TGIS_LayerVector layerSrc = (TGIS_LayerVector)GIS.Get("streets");

            if (layerSrc == null) return;
            layerSrc.Params.Line.SmartSize = 0;

            TGIS_LayerVector layerRoute = new TGIS_LayerVector()
            {
                CS = GIS.CS,
                UseConfig = false,
                Name = "RouteDisplay"
            };
            layerRoute.Params.Line.Color = TGIS_Color.FromRGB(255, 0, 0);
            layerRoute.Params.Line.Width = -2;
            layerRoute.Params.Marker.OutlineWidth = 1;
            GIS.Add(layerRoute);

            GIS.ViewState["geocoding"] = new TGIS_Geocoding(layerSrc)
            {
                Offset = 0.0001,
                RoadName = "FULLNAME",
                LFrom = "LFROMADD",
                LTo = "LTOADD",
                RFrom = "RFROMADD",
                RTo = "RTOADD",
            };

            var router = new TGIS_ShortestPath(layerSrc.Viewer.Ref);
            router.LinkTypeEvent += RtrObj_LinkTypeEvent;
            router.LoadTheData(layerSrc);
            router.RoadName = "FULLNAME";
            GIS.ViewState["route"] = router;
            GIS.VisibleExtent = layerSrc.Extent;
        }

        /// <summary>
        /// Sets the road type of a street for the router: 1 for local roads (CFCC A4 and above), 0 for main roads.
        /// </summary>
        /// <param name="_sender">the router</param>
        /// <param name="_e">the street and its road type</param>
        private static void RtrObj_LinkTypeEvent(object _sender, TGIS_LinkTypeEventArgs _e)
        {
            _e.LinkType = (string.Compare((string)_e.Shape.GetField("CFCC"), "A4") >= 0) ? 1 : 0;
        }

        /// <summary>
        /// Finds the shortest route between two addresses, draws it and fills the list of turns.
        /// </summary>
        /// <param name="gis">the viewer</param>
        /// <param name="fromAddress">the start address</param>
        /// <param name="toAddress">the end address</param>
        /// <returns>the two addresses as found, or as typed when one is not found</returns>
        private (string, string) FindRoute(TGIS_ViewerWeb gis, string fromAddress, string toAddress)
        {
            TGIS_ShortestPath rtrObj = Router(gis);
            TGIS_Geocoding geoObj = Geocoder(gis);
            if ((rtrObj == null) || (geoObj == null)) return (fromAddress, toAddress); // the map has no streets layer

            rtrObj.set_CostModifiers(0, 1.0 - ((1.0 / 11.0) * MainRoadPreference));
            rtrObj.set_CostModifiers(1, 1.0 - ((1.0 / 11.0) * LocalRoadPreference));

            int res = geoObj.Parse(fromAddress);
            if (res > 0)
                fromAddress = geoObj.get_Query(0);
            else
                fromAddress += " ???";

            if (res <= 0) return (fromAddress, toAddress);

            TGIS_Point pt_a = geoObj.get_Point(0);

            res = geoObj.Parse(toAddress);
            if (res > 0)
                toAddress = geoObj.get_Query(0);
            else
                toAddress += " ???";

            if (res <= 0) return (fromAddress, toAddress);

            TGIS_Point pt_b = geoObj.get_Point(0);

            TGIS_LayerVector layerRoute = (TGIS_LayerVector)gis.Get("RouteDisplay");

            layerRoute.RevertAll();
            rtrObj.UpdateTheData();
            rtrObj.StartPos(layerRoute.Unproject(pt_a), 5 / gis.Zoom);
            rtrObj.StopPos(layerRoute.Unproject(pt_b), 5 / gis.Zoom);

            RouteTable = new List<string>();

            string oldnam = "#$@3eqewe";
            string oldang = "";
            for (var i = 0; i < rtrObj.ItemsCount; i++)
            {
                if (oldnam != rtrObj.get_Items(i).Name)
                {
                    if (!oldnam.Equals("#$@3eqewe"))
                    {
                        RouteTable.Add("<b>" + oldang + "</b>" + oldnam);
                    }

                    oldnam = rtrObj.get_Items(i).Name;
                    string ang = "";
                    switch (rtrObj.get_Items(i).Compass)
                    {
                        case 0:
                            ang = "FORWARD "; break;
                        case 1:
                            ang = "RIGHT "; break;
                        case 2:
                            ang = "RIGHT "; break;
                        case 3:
                            ang = "RIGHT "; break;
                        case 4:
                            ang = "BACK "; break;
                        case -1:
                            ang = "LEFT "; break;
                        case -2:
                            ang = "LEFT "; break;
                        case -3:
                            ang = "LEFT "; break;
                        case -4:
                            ang = "BACK "; break;
                    }
                    oldang = ang;
                }
            };

            if (!oldnam.Equals("#$@3eqewe"))
            {
                RouteTable.Add("<b>" + oldang + "</b>" + oldnam);
            }

            TGIS_Shape shp;
            for (var i = 0; i < rtrObj.ItemsCount; i++)
            {
                shp = rtrObj.get_Items(i).Layer.GetShape(rtrObj.get_Items(i).Uid);
                if (shp == null) continue;
                layerRoute.AddShape(shp);
                if (i == 0)
                    layerRoute.Extent = shp.Extent;
            };

            shp = layerRoute.CreateShape(TGIS_ShapeType.Point);
            shp.Lock(TGIS_Lock.Extent);
            shp.AddPart();
            shp.AddPoint(pt_a);
            shp.Params.Marker.Color = TGIS_Color.FromRGB(0, 255, 0);
            shp.Unlock();

            shp = layerRoute.CreateShape(TGIS_ShapeType.Point);
            shp.Lock(TGIS_Lock.Extent);
            shp.AddPart();
            shp.AddPoint(pt_b);
            shp.Unlock();

            gis.VisibleExtent = layerRoute.Extent;
            gis.Zoom = 0.7 * gis.Zoom;

            return (fromAddress, toAddress);
        }

        /// <summary>
        /// Finds an address and marks it on the map.
        /// </summary>
        /// <param name="gis">the viewer</param>
        /// <param name="fromAddress">the address as typed</param>
        /// <returns>the address as found, or as typed when it is not found</returns>
        private static string FindAddress(TGIS_ViewerWeb gis, string fromAddress)
        {
            TGIS_Geocoding geoObj = Geocoder(gis);
            if (geoObj == null) return fromAddress; // the map has no streets layer

            var fromAddr = fromAddress;
            int res = geoObj.Parse(fromAddr);
            if (res < 0)
                fromAddr += " ???";

            TGIS_LayerVector layerSrc = (TGIS_LayerVector)gis.Get("streets");
            TGIS_LayerVector layerRoute = (TGIS_LayerVector)gis.Get("RouteDisplay");

            layerRoute.RevertAll();
            for (var i = 0; i < res; i++)
            {
                fromAddr = geoObj.get_Query(i);

                TGIS_Shape shp = layerSrc.GetShape(geoObj.get_Uid(i));
                layerRoute.AddShape(shp);
                if (i == 0)
                    layerRoute.Extent = shp.Extent;

                shp = layerSrc.GetShape(geoObj.get_UidEx(i));
                if (shp != null)
                    layerRoute.AddShape(shp);

                shp = layerRoute.CreateShape(TGIS_ShapeType.Point);
                shp.Lock(TGIS_Lock.Extent);
                shp.AddPart();
                shp.AddPoint(geoObj.get_Point(i));
                shp.Params.Marker.Color = TGIS_Color.FromRGB(0, 255, 0);
                shp.Unlock();
            };

            gis.VisibleExtent = layerRoute.Extent;
            gis.Zoom = 0.7 * gis.Zoom;

            return fromAddr;
        }

    }
}
