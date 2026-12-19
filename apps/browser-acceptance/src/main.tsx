import { useEffect, useState } from 'react';
import { createRoot } from 'react-dom/client';
import { client, headers, message, type Layer } from './infrastructure/api/client';
import { GeoMap } from './map/GeoMap.web';
import 'ol/ol.css';
import './style.css';
function App() {
    const [layers,setLayers] = useState<Layer[]>([]);
    const [selected,setSelected] = useState('reference-points');
    const [visible,setVisible] = useState(true);
    const [token,setToken] = useState('');
    const [draft,setDraft] = useState('');
    const [status,setStatus] = useState('Loading layers…');
    const [details,setDetails] = useState('Click a feature on the map.');
    const [revision,setRevision] = useState(0);
    useEffect(()=>{
        const abort = new AbortController();
        setLayers([]);setStatus('Loading layers…');
        void client.GET('/api/v1/layers',{headers:headers(token),signal:abort.signal}).then(result=>{
            if(abort.signal.aborted) return;
            if(!result.data) {setStatus(message(result.response.status));return;}
            const available = result.data.layers.filter(layer=>layer.delivery.wms && layer.permissions.render && layer.permissions.query);
            setLayers(available);setSelected(available[0]?.id ?? '');
            setStatus(available.length ? 'Layers loaded.' : 'No layers with render and identify access are available.');
        }).catch(error=>{if(error instanceof Error && error.name !== 'AbortError') setStatus('Network unavailable. Try again.');});
        return ()=>abort.abort();
    },[token,revision]);
    return <main><header><p>OPENGEOFORGE / READ-ONLY ACCEPTANCE</p><h1>Reference map</h1><p>Sofia · Synthetic CC0 data · WGS 84 data / Web Mercator view</p></header>
        <section className="layout"><aside><h2>Layers</h2><label>Selected layer<select value={selected} onChange={event=>{setSelected(event.target.value);setDetails('Click a feature on the map.');}}>{layers.map(layer=><option key={layer.id} value={layer.id}>{layer.title}</option>)}</select></label>
        <label><input type="checkbox" checked={visible} onChange={event=>setVisible(event.target.checked)}/> Show selected layer</label>
        <button onClick={()=>setRevision(value=>value+1)}>Reload</button>
        <h2>Identify</h2><p aria-live="polite">{details}</p><details><summary>Access token</summary><p>Optional for secured Gateway. Kept in memory only.</p><input aria-label="Access token" type="password" autoComplete="off" value={draft} onChange={event=>setDraft(event.target.value)}/><button onClick={()=>{setToken(draft);setDraft('');}}>Apply token</button><button onClick={()=>{setToken('');setDraft('');}}>Clear token</button></details></aside>
        <section><p role="status">{visible ? status : 'Layer hidden.'}</p>{layers.length > 0 && visible && <GeoMap key={revision} layer={selected} token={token} onStatus={setStatus} onIdentify={setDetails}/>}</section></section><footer>Reference fixture only. No external basemap, location permission or direct infrastructure access.</footer></main>;
}
const root = document.getElementById('root');
if(root) createRoot(root).render(<App/>);
