import { readFileSync } from 'node:fs'
import { strict as assert } from 'node:assert'
import { spawnSync } from 'node:child_process'
import '../src/Windows/Generated/engine.js'

const league='Standard'
const ring=['DOOM LOOP','RUBY RING','RING','ITEM LEVEL: 78','+98 TO MAXIMUM LIFE','+37% TO COLD RESISTANCE']
const from=(...lines)=>globalThis.orbQuery({league,lines})
function verify(result) {
  assert.ok(result.screenText?.includes('Ruby Ring'),result.error)
  assert.equal(result.body.query.name,undefined)
  const filters=result.body.query.stats[0].filters.filter(f=>!f.disabled)
  assert.ok(filters.some(f=>f.id.endsWith('total_life')&&f.value.min===98))
  assert.ok(filters.some(f=>f.id.endsWith('total_elemental_resistance')&&f.value.min===37))
}
try {
  verify(await from(ring))
  verify(await from(['Doom Loop Ruby Ring','Item Level: 78','+98 to maximum Life +37% to Cold Resistance']))
  verify(await from(['Doom Loop','Ruby Rlng','Item Level: 78','+98 to maximum Life','+37% to Cold Resistance']))
  assert.equal((await from(['Exalted Orb Stack Size: 1/20'])).body.query.type,'Exalted Orb')
  assert.equal((await from(['THE ETERNAL SPARK CRYSTAL FOCUS','+25% TO LIGHTNING RESISTANCE'])).body.query.name,'The Eternal Spark')
  assert.ok((await from(['CHAT','RANDOM TEXT','+44% to Lightning Resistance'])).error)
  assert.ok((await from(['Doom Loop','Ruby RIng','+98 to maximum Life','+37% to Cold Resistance'],['Exalted Orb'])).error)
  const pos=(text,x,y,w=230,h=28)=>({text,x,y,w,h})
  const column=ring.map((text,i)=>pos(text,355,180+i*45))
  const scan=(...positioned)=>globalThis.orbQuery({league,positioned})
  const byPosition=await scan(pos('CHAT',4,220,84),pos('+44% TO FIRE RESISTANCE',25,410,248),
    ...column.reverse(),pos('+88 TO MAXIMUM LIFE',355,680),pos('WORLD MAP',940,125))
  verify(byPosition)
  assert.ok(!byPosition.screenText.includes('44%') && !byPosition.screenText.includes('88'))
  assert.ok((await scan(...column,pos('EXALTED ORB',920,180),pos('STACK SIZE: 1/20',920,225))).error)
  assert.equal((await scan(pos('THE ETERNAL SPARK',320,160),pos('CRYSTAL FOCUS',360,205,150),
    pos('+25% TO LIGHTNING RESISTANCE',270,250,330))).body.query.name,'The Eternal Spark')
  assert.ok((await scan(pos('CHAT',5,200),pos('RANDOM TEXT',7,225))).error)
  const noisy=ring.map((s,i)=>pos(s.replace('RUBY RING','RUBY RIMG').replace('LIFE','LFFE').replace('RESISTANCE','RESLSTANCE'),355,180+i*45))
  verify(await scan(...noisy))
  const currency=[pos('EXALTED ORH',920,180),pos('STACK SIZE: 1/20',920,225)]
  assert.equal((await scan(...currency)).body.query.type,'Exalted Orb')
  assert.ok((await scan(currency[0])).error)
  assert.ok((await scan(pos('BUY EXALTED ORB',430,210),pos('PRICE: 1',430,260))).error)
  assert.equal((await scan(pos('EXALTED',920,180),pos('ORB',920,225),pos('STACK SIZE: 1/20',920,270))).body.query.type,'Exalted Orb')
  assert.equal((await scan(pos('THE ETERNAL SPANK',320,160),pos('CRYSTAL FOCUS',360,205,150),
    pos('+25% TO LIGHTNING RESISTANCE',270,250,330))).body.query.name,'The Eternal Spark')
  assert.ok((await scan(pos('THE ETERNAL SPANK',320,160),pos('RUBY RING',360,205,150),
    pos('+25% TO LIGHTNING RESISTANCE',270,250,330))).error)
  const positioned=[...noisy,...currency]
  assert.equal((await scan(...positioned)).ambiguous,true)
  verify(await globalThis.orbQuery({league,positioned,pointer:{x:432,y:218}}))
  assert.equal((await globalThis.orbQuery({league,positioned,pointer:{x:973,y:202}})).body.query.type,'Exalted Orb')
  assert.equal((await globalThis.orbQuery({league,positioned,pointer:{x:50,y:60}})).ambiguous,true)
  console.log('OCR: fuzzy spelling, adjacent lines, unique base, pointer and ambiguity OK')
  console.log('Positioned OCR: header pairs, column isolation, gap cutoff and ambiguity OK')
  assert.equal((await from([...ring,'+19% UNRECOGNIZED STAT'])).unknown,1)
  assert.ok((await from(ring.slice(0,4))).error)
  assert.ok((await from(['CHAT','RANDOM TEXT'])).error)
  assert.ok((await from(ring,['EXALTED ORB','STACK SIZE: 1/20'])).error)
  assert.equal((await from(['EXALTED ORB','STACK SIZE: 1/20'])).body.query.type,'Exalted Orb')
  assert.equal((await from(['THE ETERNAL SPARK','CRYSTAL FOCUS','+25% TO LIGHTNING RESISTANCE'])).body.query.name,'The Eternal Spark')
  assert.equal((await from(['WAYSTONE (TIER 14)','MONSTER LEVEL: 78'])).body.query.filters.map_filters.filters.map_tier.min,14)
  if (process.env.ORB_TEST_CROP) {
    const crops=JSON.parse(readFileSync(process.env.ORB_TEST_CROP,'utf8'))
    const raw=await globalThis.orbQuery({crops,raw:true})
    assert.ok(raw.some(line=>line.toUpperCase().includes("RUBY RING")))
    const startup=readFileSync('src/Windows/Engine.cs','utf8').split('"""')[1]
    const input=JSON.stringify({crops,league})+'\n'+readFileSync('src/Windows/Generated/engine.js','utf8')
    const proc=spawnSync(process.execPath,['--no-addons','--eval',startup],{input,encoding:'utf8',timeout:20000})
    assert.equal(proc.status,0,proc.stderr?.slice(-250))
    verify(JSON.parse(proc.stdout))
    console.log('Screen capture → local OCR → EE2 filters OK')
  }
  console.log('Tooltip, partial modifiers, unique, waystone, currency, ambiguity and rejection OK')
  process.exit(0)
} catch(e) { console.error(e); process.exit(1) }
