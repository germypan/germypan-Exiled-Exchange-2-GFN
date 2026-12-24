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
