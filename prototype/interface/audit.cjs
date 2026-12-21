// Optional desktop QA. The prototype itself has no external dependencies.
const { chromium } = require('playwright');
const { pathToFileURL } = require('node:url');
const assert = require('node:assert/strict');
const path = require('node:path');
(async () => {
  const browser = await chromium.launch({executablePath:process.env.CHROMIUM || undefined, args:['--disable-dev-shm-usage']});
  try {
    const page = await browser.newPage({viewport:{width:360,height:800}});
    page.setDefaultTimeout(2000);
    const errors = [];
    page.on('pageerror', e=>errors.push(e.message));
    await page.goto(pathToFileURL(path.resolve(__dirname,'index.html')).href);
    const show = n=>page.selectOption('#picker',String(n));
    const expect = async n=>assert.equal(await page.inputValue('#picker'),String(n));
    const tap = label=>page.getByRole('button',{name:label,exact:true}).click();
    const failures=[];
    // Test the palette from the actual stylesheet, including high-contrast overrides.
    for (const enhanced of [false,true]) {
      const ratios = await page.evaluate(enhanced=>{
        document.body.classList.toggle('contrast',enhanced);
        const style=getComputedStyle(document.body);
        function light(token){
          const value=token.startsWith('--')?style.getPropertyValue(token).trim():token;
          const rgb=value==='white'?[255,255,255]:value.slice(1).match(/../g).map(x=>parseInt(x,16));
          return rgb.map(v=>v/255).map(v=>v<=.04045?v/12.92:((v+.055)/1.055)**2.4)
            .reduce((sum,v,i)=>sum+v*[.2126,.7152,.0722][i],0);
        }
        function contrast(a,b){return (light(a)+.05)/(light(b)+.05)}
        const text=['--ink','--muted','--mint','--amber','--warning','--error'];
        return {
          text:Math.min(contrast('--mint','#0b1b20'),...text.flatMap(token=>
            ['--bg','--surface'].map(bg=>contrast(token,bg)))),
          edge:contrast('--edge','--surface')
        };
      },enhanced);
      console.log(enhanced?'Enhanced':'Standard',ratios);
      assert.ok(ratios.text>=4.5 && ratios.edge>=3);
    }
    await page.reload();
    await show(29);
    assert.ok(await page.getByRole('button',{name:'Haptics · Muted'}).isDisabled());
    await tap('Reduced motion · On');
    await tap('Haptics · Off');
    await tap('Reduced motion · Off');
    assert.ok(await page.getByRole('button',{name:'Haptics · Muted'}).isDisabled());
    await tap('Reduced motion · On');
    assert.ok(await page.getByRole('button',{name:'Haptics · On'}).isVisible());
    await tap('Defaults');
    await show(6);
    await page.check('#safe');
    await tap('Low flash · On');
    assert.ok(await page.isChecked('#safe'));
    assert.equal(await page.evaluate(()=>document.activeElement.dataset.option),'Low flash');
    await page.keyboard.press('Space');
    assert.ok(await page.evaluate(()=>document.body.classList.contains('low-flash')));
    await show(20);
    assert.ok(await page.locator('main [aria-pressed=true]').evaluate(el=>
      getComputedStyle(el,'::before').borderBottomWidth==='3px'));
    await show(14);
    await page.getByRole('status').filter({hasText:'Phase 2 · Shield open'}).waitFor();
    const trigger=page.getByRole('button',{name:'Pulse',exact:true});
    await trigger.hover();
    await page.mouse.down();
    assert.equal(await trigger.evaluate(el=>getComputedStyle(el).transform),'none');
    await page.mouse.up();
    await page.reload();
    for (const enhanced of [false,true]) {
      if(enhanced){await show(29);await tap('High contrast · Off')}
      assert.equal(await page.evaluate(()=>document.body.classList.contains('contrast')),enhanced);
      for (const [width,height] of [[360,800],[800,360],[1024,768],[1280,800]]) {
        await page.setViewportSize({width,height});
        for(let n=1;n<=30;n++){
          await show(n);
          const result=await page.evaluate(()=>{
            const issues=[];
            if(document.documentElement.scrollWidth>innerWidth) issues.push('horizontal overflow');
            if(document.querySelector('.arena')&&document.documentElement.scrollHeight>innerHeight) issues.push('HUD overflow');
            for(const el of document.querySelectorAll('header select,main button,main input,main label.check')){
              const rect=el.getBoundingClientRect();
              if(el.type==='checkbox')continue;
              if(rect.height<48||rect.width<48||rect.right>innerWidth+1||rect.left<0||
                el.scrollWidth>el.clientWidth+1||el.scrollHeight>el.clientHeight+1) issues.push(el.innerText||el.id||el.outerHTML.slice(0,48));
            }
            return issues;
          });
          if(result.length) failures.push([enhanced,width,n,result]);
          if(!enhanced && process.env.PREVIEW && [2,7,12,18,27].includes(n))await page.screenshot({path:process.env.PREVIEW+'-'+width+'-'+n+'.png'});
        }
      }
    }
    await page.reload();
    console.log('Geometry findings',failures);
    await show(1);await tap('Test startup error');await tap('Retry');
    await page.getByRole('button',{name:'Play as guest →'}).waitFor({timeout:4000});
    await expect(2);
    await tap('Play as guest →');
    await tap('Save and continue');await tap('Cancel');
    await page.check('#adult');await tap('Save and continue');await tap('Deny');await tap('Open settings');
    await tap('Allow in demo');await tap('Continue');await page.check('#safe');await tap('Enter arena');
    await tap('Play solo');await page.getByRole('button',{name:/Target Lab/}).click();await tap('Scan table');
    await tap('Stabilize');await tap('Place');await tap('Lose tracking');await tap('Recalibrate');
    await tap('Stabilize');await tap('Place');
    for (let i=0;i<3;i++)await tap('Pulse');
    await expect(25);await tap('Progress');await tap('Claim +20');
    assert.ok(await page.getByRole('button',{name:'Claimed +20'}).isDisabled());
    await tap('Milestones');await tap('Claim +15');
    await page.getByText('48 local credits',{exact:false}).waitFor();
    await tap('Equipment');await tap('Vesper · Earned');
    await page.getByText('Equipped · Vesper',{exact:false}).waitFor();
    await tap('‹ Back');await tap('‹ Back');await tap('Play together');await tap('Create room');
    await tap('Team Reactor');await tap('Open private room');await tap('Team setup');await tap('Confirm teams');
    const calibrate=async()=>{for(const label of ['O','F','R','O again'])await tap('Mark '+label);await tap('Ready');await tap('Start match');await expect(22)};
    await tap('Align marker');await calibrate();await tap('Disconnect');await tap('Retry and realign');await calibrate();
    await tap('Pause');await tap('Leave match');await tap('Equipment');await tap('Solar');await tap('Shop');
    await page.getByText('Aurora · ₹99 sample',{exact:false}).click();await tap('Cancel purchase');await tap('Done');await expect(27);
    await tap('Shop');await page.getByText('Ad-free · ₹149 sample',{exact:false}).click();
    await tap('Simulate pending');await page.getByText('Ad-free · Pending approval').waitFor();
    await tap('Restore purchases');await tap('Approve pending');
    await page.getByText('Ad-free · Demo owned').waitFor();
    await tap('Restore purchases');await page.getByText('Restored in this tab · Ad-free').waitFor();await tap('Done');
    await show(29);await tap('Reset data');await tap('Cancel');await expect(29);
    await show(5);await tap('Test unavailable');await page.getByRole('dialog').getByRole('button',{name:'Practice'}).click();
    await page.check('#safe');await tap('Enter arena');await tap('Screen practice');
    await tap('Pause');await tap('Resume');
    for(let i=0;i<3;i++)await tap('Pulse');
    await page.getByText('Practice complete · No rewards').waitFor();
    await tap('Home');await tap('Set up AR');await expect(4);
    await show(17);await tap('Connect');await tap('Align marker');
    for(const label of ['O','F','R','O again'])await tap('Mark '+label);
    await tap('Ready');await tap('Simulate host start');await expect(21);
    for(let i=0;i<3;i++)await tap('Pulse');
    await page.getByText('No solo rewards').waitFor();
    await tap('Progress');await page.getByText('48 local credits',{exact:false}).waitFor();
    await show(30);await tap('Reset data');await tap('Erase and exit');await expect(2);
    await show(26);await page.getByText('0 local credits',{exact:false}).waitFor();
    await tap('Equipment');await page.getByText('Vesper · Locked',{exact:false}).waitFor();
    await tap('Shop');await page.getByText('Ad-free · ₹149 sample',{exact:false}).waitFor();
    assert.deepEqual(errors,[]);assert.deepEqual(failures,[]);
    console.log('Passed 240 screen checks and interactive flows.');
  }finally{await browser.close()}
})().catch(e=>{console.error(e);process.exitCode=1});
