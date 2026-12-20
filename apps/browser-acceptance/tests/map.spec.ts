import { test, expect } from '@playwright/test';
import { readFileSync } from 'node:fs';
test('real Gateway map, layer selection, visibility and identify', async ({page})=>{
    const requests:string[]=[];
    page.on('request', request=>requests.push(request.url()));
    await page.goto('/');
    const tokensPath = process.env.OGF_TEST_TOKENS;
    if(tokensPath){
        const tokens = JSON.parse(readFileSync(tokensPath,'utf8')) as Record<string,string>;
        await page.context().setExtraHTTPHeaders({Authorization: `Bearer ${tokens.user ?? ''}`});
        await page.getByRole('button',{name:'Reload'}).click();
    }
    await expect(page.getByRole('status')).toContainText('Map ready');
    await expect.poll(async()=>page.locator('canvas').evaluateAll(canvases=>canvases.some(canvas=>{if(!(canvas instanceof HTMLCanvasElement)) return false;const context=canvas.getContext('2d');if(!context) return false;const pixels=context.getImageData(0,0,canvas.width,canvas.height).data;for(let i=0;i<pixels.length;i+=4){if((pixels[i+3]??0)>0 && (pixels[i]??0)>120 && (pixels[i+1]??255)<100) return true;}return false;}))).toBeTruthy();
    const map = page.getByRole('region',{name:'Reference map near Sofia'});
    // Use the exact map center rather than a viewport-dependent screen coordinate.
    const box = await map.boundingBox();
    if(!box) throw new Error('Map has no layout');
    await map.click({position:{x:box.width/2,y:box.height/2}});
    await expect(page.locator('aside')).toContainText('Sofia verification point');
    await page.getByLabel('Show selected layer').uncheck();
    await expect(map).toHaveCount(0);
    await page.getByLabel('Show selected layer').check();
    const rendered = page.waitForResponse(response=>response.url().includes('/maps/wms?') && new URL(response.url()).searchParams.get('LAYERS') === 'reference-lines' && response.status() === 200);
    await page.getByRole('combobox',{name:'Selected layer'}).selectOption('reference-lines');
    await rendered;
    await expect(page.getByRole('status')).toContainText('Map ready');
    expect(requests.every(url=>url.startsWith('http://127.0.0.1:5173/') || url.startsWith('blob:http://127.0.0.1:5173/'))).toBeTruthy();
    await page.screenshot({path:'test-results/reference-map.png',fullPage:true});
});
test('unauthorized and unavailable states are understandable',async({page})=>{
    await page.route('**/api/v1/layers',route=>route.fulfill({status:401,contentType:'application/problem+json',body:'{}'}));
    await page.goto('/');
    await expect(page.getByRole('status')).toContainText('Sign in');
    await page.unroute('**/api/v1/layers');
    await page.route('**/api/v1/layers',route=>route.fulfill({status:503,contentType:'application/problem+json',body:'{}'}));
    await page.getByRole('button',{name:'Reload'}).click();
    await expect(page.getByRole('status')).toContainText('Backend unavailable');
});
