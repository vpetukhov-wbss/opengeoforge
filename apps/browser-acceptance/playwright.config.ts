import { defineConfig } from '@playwright/test';
export default defineConfig({testDir:'tests',timeout:60000,expect:{timeout:15000},workers:1,use:{baseURL:'http://127.0.0.1:5173',viewport:{width:1100,height:850}},webServer:{command:'npm run dev',url:'http://127.0.0.1:5173',reuseExistingServer:false},reporter:'list'});
