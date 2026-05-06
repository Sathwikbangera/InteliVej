window.mapInstances = {};

window.initializeMap = function (mapId, lat, lon) {
    var center = ol.proj.fromLonLat([lon, lat]);

    var markerFeature = new ol.Feature({ geometry: new ol.geom.Point(center) });
    var markerLayer = new ol.layer.Vector({
        source: new ol.source.Vector({ features: [markerFeature] }),
        style: new ol.style.Style({
            image: new ol.style.Circle({
                radius: 9,
                fill: new ol.style.Fill({ color: '#667eea' }),
                stroke: new ol.style.Stroke({ color: '#ffffff', width: 2.5 })
            })
        })
    });

    var map = new ol.Map({
        target: mapId,
        layers: [
            new ol.layer.Tile({ source: new ol.source.OSM() }),
            markerLayer
        ],
        view: new ol.View({ center: center, zoom: 16 })
    });

    window.mapInstances[mapId] = { map: map, markerLayer: markerLayer };
};

window.updateMap = function (mapId, lat, lon) {
    var instance = window.mapInstances[mapId];
    if (!instance) return;
    var center = ol.proj.fromLonLat([lon, lat]);
    instance.map.getView().animate({ center: center, zoom: 16, duration: 400 });
    var features = instance.markerLayer.getSource().getFeatures();
    if (features.length > 0) features[0].getGeometry().setCoordinates(center);
};

window.destroyMap = function (mapId) {
    var instance = window.mapInstances[mapId];
    if (instance) {
        instance.map.setTarget(null);
        delete window.mapInstances[mapId];
    }
};
