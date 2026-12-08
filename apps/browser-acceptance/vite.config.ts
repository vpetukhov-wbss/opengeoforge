import { defineConfig } from 'vite';
// Development only: fixed public Gateway, never private GIS infrastructure.
export default defineConfig({server:{port:5173,strictPort:true,proxy:{'/api': 'http://127.0.0.1:5080','/maps':'http://127.0.0.1:5080'}}});
