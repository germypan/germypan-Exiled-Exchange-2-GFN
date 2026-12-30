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
  assert.equal((await check(sample)).body.query.status.option,'online')
  // Reconstructed from the Dusk Twine screenshots, including the manual minima.
  const belt=`Item Class: Belts
Rarity: Rare
Dusk Twine
Rawhide Belt
--------
Item Level: 80
--------
37% increased Life Recovery from Flasks (implicit)
Has 2 Charm Slots (implicit)
--------
+34% to Lightning Resistance
+19 to Strength
34% increased Flask Life Recovery rate
23 Life Regeneration per second
`
  const select=(options)=>globalThis.orbQuery({text:belt,league:'Standard',options})
  const defaults=await check(belt)
  const initial=await select({all:true})
  assert.equal(defaults.active,'filters.preset_pseudo')
  assert.ok(filters(defaults).length<filters(initial).length)
  assert.ok((await select({preset:'missing'})).error)
  assert.ok((await select({listing:'missing'})).error)
  assert.ok((await select({range:-1})).error)
  for(const listing of ['available','any','online','securable']) {
    const chosen=await select({listing,collapse:false})
    assert.equal(chosen.body.query.status.option,listing)
    assert.equal(chosen.body.query.filters.trade_filters?.filters?.collapse,undefined)
  }
  for(const preset of defaults.presets) assert.equal((await select({preset})).active,preset)
  assert.equal(initial.body.query.status.option,'securable')
  assert.equal(initial.similar,undefined)
  const thresholds=[31,31,17,33,2,30,23]
  const adjusted=await globalThis.orbQuery({text:belt,league:'Conquerors of Wraeclast',
    edits:initial.mods.map(({index,enabled})=>({index,enabled,min:thresholds[index],max:null}))})
  assert.equal(adjusted.body.query.status.option,'securable')
  assert.equal(adjusted.body.query.filters.type_filters.filters.category.option,'accessory.belt')
  assert.equal(adjusted.body.query.filters.trade_filters.filters.collapse.option,'true')
  assert.deepEqual(filters(adjusted).map(f=>f.value.min),[31,17,33,2,30,23])
  assert.ok(!filters(adjusted).some(f=>f.id.endsWith('total_lightning_resistance')))
  assert.equal(adjusted.similar,undefined)
  const result = await globalThis.orbQuery({text:ring,league:'Standard',options:{all:true}})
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
    if(name==='RareItem') assert.equal(q.body.query.filters.equipment_filters.filters.dps.min,155)
    if(name==='WandRareItem'||name==='UniqueItem') assert.ok(filters(q).length>0,name)
    if(name==='WandRareItem') {
      const prefix=q.mods.find(m=>m.name.includes('Chaos Damage'))
      const suffix=q.mods.find(m=>m.name.includes('Mana Regeneration'))
      assert.equal(prefix.affix,'prefix')
      assert.equal(prefix.tiers,'T4')
      assert.equal(suffix.tiers,'T1')
      const bounded=await check(text.replace('71(65-74)','125(100-150)'))
      const manual=bounded.mods.map(m=>({index:m.index,enabled:m.index===prefix.index,min:m.index===prefix.index?90:null,max:null}))
      const wider=await globalThis.orbQuery({text:text.replace('71(65-74)','125(100-150)'),league:'Standard',edits:manual})
      assert.ok(filters(wider).some(f=>f.value?.min===90))
      assert.equal(wider.mods[prefix.index].tiers,'T4')
      assert.equal(suffix.affix,'suffix')
      const edits=q.mods.map(m=>({index:m.index,enabled:m.enabled,min:null,max:null}))
      Object.assign(edits[prefix.index],{enabled:true,min:60,max:75})
      Object.assign(edits[suffix.index],{enabled:true,min:15,max:25})
      const modified=filters(await globalThis.orbQuery({text,league:'Standard',edits}))
      assert.ok(modified.some(f=>f.value?.min===60 && f.value.max===75))
      assert.ok(modified.some(f=>f.value?.min===15 && f.value.max===25))
    }
    if(name==='RareItem') assert.equal(q.body.query.name,undefined)
    if(name==='UniqueItem') {
      assert.equal(q.body.query.name,'The Eternal Spark')
    }
    assert.equal(q.similar,undefined)
    for(const preset of q.presets){
      const chosen=await globalThis.orbQuery({text,league:'Standard',options:{preset}})
      assert.equal(chosen.active,preset)
      if(preset===q.active) assert.deepEqual(chosen.body,q.body)
    }
  }
  const regalia=`Item Class: Body Armours
Rarity: Unique
Morior Invictus
Grand Regalia
--------
Item Level: 80
--------
{ Corruption Enhancement }
17(10-20)% of Damage taken Recouped as Life (enchant)
--------
+30 to Armour (rune)
+30 to Evasion Rating (rune)
+10 to maximum Energy Shield (rune)
+165 to maximum Life (rune)
5% increased maximum Life (rune)
--------
{ Unique Modifier }
381% increased Armour, Evasion and Energy Shield
10% increased Global Armour, Evasion and Energy Shield per Socket filled
+13% to Chaos Resistance per Socket filled
+53 to maximum Life per Socket filled
--------
Corrupted
`
  const unique=await check(regalia)
  assert.deepEqual(unique.mods.map(m=>m.tag),['corrupted','rune','rune','rune','rune','rune','explicit','variant','variant','variant'])
  assert.equal(unique.body.query.name,'Morior Invictus')
  for(const index of [0,4,9]){
    const single=await check(regalia,[index])
    assert.deepEqual(single.mods.filter(m=>m.enabled).map(m=>m.index),[index])
    assert.equal(filters(single).length,1)
  }
  // Synthetic tooltips check identity and routing independently of actual item rolls.
  const leagueData=JSON.parse(readFileSync('engine/league-data.json','utf8'))
  for(const entry of leagueData.items.filter(x=>x.unique)) {
    const lines=[entry.name,entry.unique.base,'Item Level: 80','+30 to maximum Life']
    const parsed=await globalThis.orbQuery({league:'Standard',lines:[lines]})
    assert.equal(parsed.body?.query?.name,entry.name)
    assert.equal(parsed.body?.query?.type,entry.unique.base)
  }
  for(const [line,id] of [['Greater Forgemark (Jewellery)','explicit.forgemarked|8'],
      ['Grants Skill: Level 18 Stormhunt','skill.stormhunt'],
      ['Grants Skill: Level 18 Kinetic Overload','skill.kinetic_overload']]) {
    const lines=['Doom Loop','Ruby Ring',line]
    for(const input of [{lines:[lines]},{text:ring.replace('+98 to maximum Life',line)}]) {
      const q=await globalThis.orbQuery({league:'Standard',...input,options:{all:true}})
      assert.ok(q.body?.query.stats.some(group=>group.filters.some(f=>f.id===id)),id)
    }
  }
  const runeCheck=await globalThis.orbQuery({league:'Standard',lines:[['Lesser Charging Rune','Stack Size: 1/10']]})
  assert.equal(runeCheck.body?.query.type,'Lesser Charging Rune')
  const startup=readFileSync('src/Windows/Engine.cs','utf8').split('"""')[1]
  const input=JSON.stringify({text:ring,league:'Standard',options:{all:true}})+'\n'+readFileSync('src/Windows/Generated/engine.js','utf8')
  const run=spawnSync(process.execPath,['--no-addons','--eval',startup],{input,encoding:'utf8',timeout:12000})
  assert.equal(run.status,0,run.stderr?.slice(-250))
  assert.deepEqual(JSON.parse(run.stdout),JSON.parse(JSON.stringify(result)))
  console.log('Parser autonomo: 11 oggetti, filtri, testo non valido e processo isolato OK')
  process.exit(0)
} catch(e) { console.error(e); process.exit(1) }
