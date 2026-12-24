import { strict as assert } from 'node:assert'
import { readFileSync } from 'node:fs'
import { spawnSync } from 'node:child_process'
import { resolve } from 'node:path'
import '../src/Windows/Generated/engine.js'

const files = readFileSync(resolve(process.env.EE2_ROOT || 'upstream/ee2','renderer/specs/Parser/items.ts'),'utf8').replaceAll('\r\n','\n')
const sample = readFileSync('docs/ESEMPIO.txt','utf8').replaceAll('\r\n','\n')
const ring='Item Class: Rings\nRarity: Rare\nDoom Loop\nRuby Ring\n--------\nItem Level: 78\n--------\n+98 to maximum Life\n+37% to Cold Resistance\n'
const check=(text,enabled)=>globalThis.orbQuery({text,league:'Standard',enabled})
const filters=q=>q.body.query.stats.flatMap(s=>s.filters).filter(s=>!s.disabled)
try {
  assert.equal((await check(sample)).body.query.type,'Exalted Orb')
  const result = await check(ring)
  assert.equal(result.body.query.name,undefined)
  assert.equal(result.body.query.filters.type_filters.filters.category.option,'accessory.ring')
  assert.ok(filters(result).some(f=>f.id.endsWith('total_life') && f.value.min===98))
  assert.ok(filters(result).some(f=>f.id.endsWith('total_elemental_resistance') && f.value.min===37))
  const cold=result.mods.find(m=>m.name.includes('Cold Resistance'))
  const refined=filters(await check(ring,[cold.index]))
  assert.ok(refined.some(f=>f.id.endsWith('total_cold_resistance') && f.value.min===37))
  assert.ok(!refined.some(f=>f.id.endsWith('total_life')))
  assert.ok((await check('invalid')).error)
  for(const name of ['NormalItem','RareItem','UniqueItem','UncutSkillGem','RareMap','RareWithImplicit','WandRareItem','HighDamageRareItem','ArmourHighValueRareItem']){
    const text=files.split('export const '+name+' = new TestItem(`')[1].split('`')[0]
    const q=await check(text)
    assert.ok(q.body?.query,name)
    assert.equal(q.body.sort.price,'asc')
    if(name==='RareItem'||name==='WandRareItem'||name==='UniqueItem') assert.ok(filters(q).length>0,name)
    if(name==='RareItem') assert.equal(q.body.query.name,undefined)
    if(name==='UniqueItem') assert.equal(q.body.query.name,'The Eternal Spark')
  }
  const startup=readFileSync('src/Windows/Engine.cs','utf8').split('"""')[1]
  const input=JSON.stringify({text:ring,league:'Standard'})+'\n'+readFileSync('src/Windows/Generated/engine.js','utf8')
  const run=spawnSync(process.execPath,['--no-addons','--eval',startup],{input,encoding:'utf8',timeout:12000})
  assert.equal(run.status,0,run.stderr?.slice(-250))
  assert.deepEqual(JSON.parse(run.stdout),JSON.parse(JSON.stringify(result)))
  console.log('Parser autonomo: 11 oggetti, filtri, testo non valido e processo isolato OK')
  process.exit(0)
} catch(e) { console.error(e); process.exit(1) }
