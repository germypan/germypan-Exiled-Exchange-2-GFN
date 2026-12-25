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
  const edits = result.mods.map(m=>({index:m.index,enabled:m.enabled,min:null,max:null}))
  const life = result.mods.find(m=>m.name.includes("maximum Life"))
  assert.ok(life.editable)
  Object.assign(edits[life.index],{min:80,max:112})
  Object.assign(edits[cold.index],{enabled:true,max:42})
  const apply=()=>globalThis.orbQuery({text:ring,league:'Standard',edits})
  const changed=await apply()
  assert.deepEqual(filters(changed).find(f=>f.id.endsWith("total_life")).value,{min:80,max:112})
  assert.equal(changed.mods[life.index].max,'112')
  assert.deepEqual(JSON.parse(JSON.stringify(filters(changed).find(f=>f.id.endsWith("total_cold_resistance")).value)),{max:42})
  edits[life.index].min=115
  assert.ok((await apply()).error)
  edits[life.index].min=null
  edits[life.index].max=null
  assert.deepEqual(JSON.parse(JSON.stringify(filters(await apply()).find(f=>f.id.endsWith("total_life")).value)),{})
  edits[life.index].enabled=false
  assert.ok(!filters(await apply()).some(f=>f.id.endsWith("total_life")))
  edits[life.index].index=99
  assert.ok((await apply()).error)
  assert.ok((await check('invalid')).error)
  for(const name of ['NormalItem','RareItem','UniqueItem','UncutSkillGem','RareMap','RareWithImplicit','WandRareItem','HighDamageRareItem','ArmourHighValueRareItem']){
    const text=files.split('export const '+name+' = new TestItem(`')[1].split('`')[0]
    const q=await check(text)
    assert.ok(q.body?.query,name)
    assert.equal(q.body.sort.price,'asc')
    if(name==='RareItem'||name==='WandRareItem'||name==='UniqueItem') assert.ok(filters(q).length>0,name)
    if(name==='WandRareItem') {
      const prefix=q.mods.find(m=>m.name.includes('Chaos Damage'))
      const suffix=q.mods.find(m=>m.name.includes('Mana Regeneration'))
      assert.equal(prefix.affix,'prefix')
      assert.equal(suffix.affix,'suffix')
      const edits=q.mods.map(m=>({index:m.index,enabled:m.enabled,min:null,max:null}))
      Object.assign(edits[prefix.index],{min:60,max:75})
      Object.assign(edits[suffix.index],{min:15,max:25})
      const modified=filters(await globalThis.orbQuery({text,league:'Standard',edits}))
      assert.ok(modified.some(f=>f.value.min===60 && f.value.max===75))
      assert.ok(modified.some(f=>f.value.min===15 && f.value.max===25))
    }
    if(name==='RareItem') assert.equal(q.body.query.name,undefined)
    if(name==='UniqueItem') {
      assert.equal(q.body.query.name,'The Eternal Spark')
      assert.equal(q.similar.body.query.name,q.body.query.name)
      assert.equal(q.similar.body.query.type,q.body.query.type)
      assert.deepEqual(q.similar.body.query.filters,q.body.query.filters)
      assert.equal(filters(q.similar).length,0)
      assert.equal((await check(text,[0])).similar,undefined)
    }
    if(name==='HighDamageRareItem' || name==='ArmourHighValueRareItem' || name==='WandRareItem') {
      assert.deepEqual(q.similar.body.query.filters.type_filters,q.body.query.filters.type_filters)
      const active=q.similar.mods.filter(m=>m.enabled)
      assert.ok(active.length<q.mods.filter(m=>m.enabled).length)
      assert.ok(active.some(m=>/Physical DPS|Armour:|Chaos Bolt/.test(m.name)),name)
    }
  }
  const startup=readFileSync('src/Windows/Engine.cs','utf8').split('"""')[1]
  const input=JSON.stringify({text:ring,league:'Standard'})+'\n'+readFileSync('src/Windows/Generated/engine.js','utf8')
  const run=spawnSync(process.execPath,['--no-addons','--eval',startup],{input,encoding:'utf8',timeout:12000})
  assert.equal(run.status,0,run.stderr?.slice(-250))
  assert.deepEqual(JSON.parse(run.stdout),JSON.parse(JSON.stringify(result)))
  console.log('Parser autonomo: 11 oggetti, filtri, testo non valido e processo isolato OK')
  process.exit(0)
} catch(e) { console.error(e); process.exit(1) }
