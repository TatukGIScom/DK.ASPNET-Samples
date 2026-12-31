/*
 * L.TatukGIS.js - a Leaflet layer with the map of a TatukGIS viewer (DK for ASP.NET Core), for the sample
 * Samples-API-Special/LeafletHybrid.
 *
 * Leaflet leads: it moves and zooms the map (drag, wheel, pinch, keys) and draws its tiles. After each move the layer
 * asks the viewer on the server for the view of the Leaflet map (command VisibleExtent) and shows the image of the
 * answer as an image overlay of Leaflet, which Leaflet moves and scales with the map until the next image comes. The
 * viewer is the map of the session: its layers, legend and server code (GIS.Invoke) work as on other pages, and an
 * answer to any of them (a layer turned off in the legend) shows its image too.
 *
 * The viewer: Web Mercator (EPSG:3857), a transparent background (Color) and the image format Png, RestrictedDrag
 * off; its element is out of sight and has the size of the Leaflet map (the layer sends the new size when the map
 * is resized).
 *
 *   const dk = L.tatukGISLayer(GIS, { opacity: 0.9 }).addTo(map);
 *   dk.setOpacity(0.5);
 *   dk.on("load", (e) => console.log(e.src, e.bounds));   // an image of the viewer is shown
 */
(function () {
    "use strict";

    const proj = L.Projection.SphericalMercator;

    L.TatukGISLayer = L.Layer.extend({
        options: {
            // opacity of the map of the viewer, 0..1
            opacity: 1,
            // pane of the image overlays
            pane: "overlayPane",
            // class of the image elements, besides gis-leaflet-image
            className: ""
        },

        /**
         * @param {TGIS_ViewerWeb} _viewer viewer of the page (window[name])
         * @param {object} [_options] options
         */
        initialize: function (_viewer, _options) {
            L.setOptions(this, _options);
            this._viewer = _viewer;
            this._image = null;   // the overlay shown
            this._next = null;    // the overlay that loads
            this._src = "";       // its image
            this._want = null;    // the view of the Leaflet map, Web Mercator [xmin, ymin, xmax, ymax]
            this._asked = null;   // the view asked for and not answered yet
            this._onAnswer = this._answer.bind(this);
        },

        onAdd: function (_map) {
            this._viewer.AddEventListener("endrequest", this._onAnswer);
            _map.on("moveend", this._ask, this);
            _map.on("resize", this._resize, this);
            this._resize();
        },

        onRemove: function (_map) {
            this._viewer.RemoveEventListener("endrequest", this._onAnswer);
            _map.off("moveend", this._ask, this);
            _map.off("resize", this._resize, this);
            if (this._image)
                this._image.remove();
            if (this._next)
                this._next.remove();
            this._image = this._next = null;
            this._src = "";
            this._asked = null;
        },

        /**
         * The opacity of the map of the viewer.
         * @param {number} _opacity 0..1
         * @returns {L.TatukGISLayer} this layer
         */
        setOpacity: function (_opacity) {
            this.options.opacity = _opacity;
            if (this._image)
                this._image.setOpacity(_opacity);
            return this;
        },

        /**
         * The image overlay shown, or null.
         * @returns {L.ImageOverlay} overlay
         */
        getImage: function () {
            return this._image;
        },

        // the viewer gets the size of the map (when they differ), then the view of the map
        _resize: function () {
            const size = this._map.getSize();
            const div = this._viewer.GisMainDiv();
            if (div && ((div.clientWidth !== size.x) || (div.clientHeight !== size.y))) {
                const self = this;
                this._viewer.Resize(size.x, size.y, function () {
                    self._ask();
                });
            } else {
                this._ask();
            }
        },

        // the view of the map is asked for at once, unless a view asked for is not answered yet: its answer asks
        // for the newest view then, so the requests do not pile up while the map moves
        _ask: function () {
            if (!this._map)
                return;
            const bounds = this._map.getBounds();
            const sw = proj.project(bounds.getSouthWest());
            const ne = proj.project(bounds.getNorthEast());
            this._want = [sw.x, sw.y, ne.x, ne.y];
            if (this._asked)
                return;
            this._asked = this._want;
            this._viewer.SendGisCommand("VisibleExtent", this._want);
        },

        // an answer of the viewer (to the layer, or to the page): its image is shown at its extent
        _answer: function (_event) {
            if (!this._map)
                return;
            const asked = this._asked;
            this._asked = null;
            const parts = (this._viewer.GetWrapperLine() || "").split(";");
            const ext = parts.slice(1, 5).map(Number);
            if (parts[0] && (ext.length === 4) && ext.every(isFinite) && (parts[0] !== this._src))
                this._show(parts[0], ext);
            // the map moved since, or the request ended without an image (aborted): ask for the view of now
            if (asked && ((asked !== this._want) || (_event && _event.Status && (_event.Status !== "done"))))
                this._ask();
        },

        // the new image is shown when it is loaded, in place of the one before (no blank map between them)
        _show: function (_src, _ext) {
            const bounds = L.latLngBounds(proj.unproject(L.point(_ext[0], _ext[1])),
                                          proj.unproject(L.point(_ext[2], _ext[3])));
            const overlay = L.imageOverlay(_src, bounds, {
                opacity: 0,
                pane: this.options.pane,
                interactive: false,
                className: ("gis-leaflet-image " + this.options.className).trim()
            });
            if (this._next)
                this._next.remove();
            this._next = overlay;
            this._src = _src;
            const self = this;
            overlay.once("load", function () {
                if (self._next !== overlay)
                    return; // a newer image came meanwhile
                overlay.setOpacity(self.options.opacity);
                if (self._image)
                    self._image.remove();
                self._image = overlay;
                self._next = null;
                self.fire("load", { src: _src, bounds: bounds });
            });
            overlay.addTo(this._map);
        }
    });

    /**
     * A Leaflet layer with the map of a TatukGIS viewer.
     * @param {TGIS_ViewerWeb} _viewer viewer of the page
     * @param {object} [_options] options: opacity, pane, className
     * @returns {L.TatukGISLayer} layer
     */
    L.tatukGISLayer = function (_viewer, _options) {
        return new L.TatukGISLayer(_viewer, _options);
    };
})();
