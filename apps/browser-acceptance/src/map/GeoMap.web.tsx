import { useEffect, useRef } from 'react';
import Map from 'ol/Map.js';
import View from 'ol/View.js';
import ImageLayer from 'ol/layer/Image.js';
import Static from 'ol/source/ImageStatic.js';
import { fromLonLat, toLonLat, transformExtent } from 'ol/proj.js';
import { client, headers, message } from '../infrastructure/api/client';
const bounds = [23.3179,42.6937,23.3259,42.7017];
export function GeoMap({layer,token,onStatus,onIdentify}: {layer:string;token:string;onStatus:(text:string)=>void;onIdentify:(text:string)=>void}) {
    const target = useRef<HTMLDivElement>(null);
    useEffect(() => {
        if (!target.current) return;
        const controller = new AbortController();
        let objectUrl: string | undefined;
        const map = new Map({target:target.current,view:new View({projection:'EPSG:3857',center:fromLonLat([23.3219,42.6977]),zoom:16,minZoom:15,maxZoom:19})});
        let identify: AbortController | undefined;
        map.on('singleclick', event => {
            identify?.abort(); const current = new AbortController(); identify = current;
            const coordinate = toLonLat(event.coordinate);
            const longitude = coordinate[0]; const latitude = coordinate[1];
            if (longitude === undefined || latitude === undefined || longitude < 23.3179 || longitude > 23.3259 || latitude < 42.6937 || latitude > 42.7017) {
                onIdentify('Choose a location inside the reference extent.'); return;
            }
            onIdentify('Identifying…');
            void client.GET('/api/v1/identify/{layerId}', {params:{path:{layerId:layer},query:{bbox:bounds.join(','),longitude,latitude,radiusMeters:50,limit:10}},headers:headers(token),signal:current.signal})
                .then(result => {if (!current.signal.aborted) onIdentify(result.data ? result.data.features.map(f=>f.properties.name).join(', ') || 'No features at this location.' : message(result.response.status));})
                .catch(error => {if (error instanceof Error && error.name !== 'AbortError') onIdentify('Network unavailable. Try again.');});
        });
        onStatus('Loading map…');
        void client.GET('/maps/wms',{params:{query:{SERVICE:'WMS',REQUEST:'GetMap',VERSION:'1.1.1',LAYERS:layer,FORMAT:'image/png',SRS:'EPSG:4326',BBOX:bounds.join(','),WIDTH:512,HEIGHT:512}},headers:headers(token),signal:controller.signal,parseAs:'blob'})
            .then(result => {
                if (controller.signal.aborted) return;
                if (!result.data) {onStatus(message(result.response.status)); return;}
                objectUrl = URL.createObjectURL(result.data);
                const source = new Static({url:objectUrl,imageExtent:bounds,projection:'EPSG:4326'});
                source.on('imageloadend',()=>onStatus('Map ready. Click a feature to identify it.'));
                source.on('imageloaderror',()=>onStatus('Map image could not be displayed.'));
                map.addLayer(new ImageLayer({source}));
                map.getView().fit(transformExtent(bounds,'EPSG:4326','EPSG:3857'),{size:map.getSize(),padding:[20,20,20,20]});
            }).catch(error=>{if(error instanceof Error && error.name !== 'AbortError') onStatus('Network unavailable. Try again.');});
        return () => {controller.abort();identify?.abort();map.setTarget(undefined);map.dispose();if(objectUrl) URL.revokeObjectURL(objectUrl);};
    },[layer,token,onStatus,onIdentify]);
    return <div ref={target} className="map" role="region" aria-label="Reference map near Sofia" tabIndex={0}/>;
}
