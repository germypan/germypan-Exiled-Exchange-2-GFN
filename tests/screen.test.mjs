import { readFileSync } from 'node:fs'
import { strict as assert } from 'node:assert'
import { spawnSync } from 'node:child_process'
import '../src/Windows/Generated/engine.js'

const league='Standard'
const ring=['DOOM LOOP','RUBY RING','RING','ITEM LEVEL: 78','+98 TO MAXIMUM LIFE','+37% TO COLD RESISTANCE']
const raiment=['INCANDESCENT FLOWING RAIMENT','BODY ARMOUR','ENERGY SHIELD: 239','REQUIRES: LEVEL 70, 121 INT','43% INCREASED MANA REGENERATION RATE','+86 TO MAXIMUM ENERGY SHIELD']
const from=(...lines)=>globalThis.orbQuery({league,lines})
function verify(result) {
  assert.ok(result.screenText?.includes('Ruby Ring'),result.error)
  assert.equal(result.body.query.name,undefined)
  const filters=result.body.query.stats[0].filters.filter(f=>!f.disabled)
  assert.ok(filters.some(f=>f.id.endsWith('total_life')&&f.value.min===98))
  assert.ok(filters.some(f=>f.id.endsWith('total_elemental_resistance')&&f.value.min===37))
}
try {
  const magic=await globalThis.orbQuery({league,target:'Items',pointer:{x:1410,y:627},positioned:raiment.map((text,i)=>({text,x:1418-text.length*5,y:[408,446,468,499,531,562][i],w:text.length*10,h:16}))})
  assert.ok(magic.screenText.includes('Rarity: Magic\nIncandescent Flowing Raiment'))
  assert.ok(magic.screenText.includes('Energy Shield: 239') && magic.screenText.includes('+86 to maximum Energy Shield'))
  assert.ok(magic.mods.some(m=>m.name.includes('Mana Regeneration') && m.min==='43'))
  assert.equal(magic.body.query.filters.type_filters.filters.category.option,'armour.chest')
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
  const shortcut=(target,x,y)=>globalThis.orbQuery({league,target,positioned,pointer:{x,y}})
  verify(await shortcut('Items',432,218))
  assert.equal((await shortcut('Currency',973,202)).body.query.type,'Exalted Orb')
  for(const wrong of [await shortcut('Currency',432,218),await shortcut('Items',973,202),
    await globalThis.orbQuery({league,target:'Items',lines:[['CHAOS ORB','Stack Size: 1/20']]}),
    await globalThis.orbQuery({league,target:'Currency',lines:[ring]})]) {
    assert.ok(wrong.wrongTarget && !wrong.body && !wrong.screenText)
  }
  assert.ok((await shortcut('Items',50,60)).ambiguous)
  assert.equal((await shortcut('Currency',50,60)).body.query.type,'Exalted Orb')
  const coins=[...currency,pos('CHAOS ORB',1300,180),pos('Stack Size: 5/20',1300,225)]
  const multi=await globalThis.orbQuery({league,target:'Currency',positioned:coins,pointer:{x:973,y:202}})
  assert.deepEqual(multi.currencies,[{name:'Exalted Orb',count:1},{name:'Chaos Orb',count:5}])
  assert.equal((await globalThis.orbQuery({league,target:'Currency',positioned:coins.slice(0,3)})).currencies[1].count,null)
  console.log('Shortcuts: pointed item and currency, mismatch, ambiguity and manual scan OK')
  // Two vertically stacked weapon cards, both on a base without an icon.
  const card=(title,y,stats)=>[title,'MOLTEN SHORTSWORD','ONE HAND SWORD',...stats,'-B/O 1 CHAOS'].map((text,i)=>({text,x:291-text.length*4,y:y+i*20,w:text.length*8,h:13}))
  const first=card('HONOUR IMPALER',180,['Physical Damage: 64-117','Elemental Damage: 18-34, 4-82','Critical Hit Chance: 5.00%','Attacks per Second: 1.45','Item Level: 81','Requires: Level 79, 82 Str, 102 Dex','Ignites you inflict deal Damage 18% faster','48% increased Physical Damage','Adds 4 to 82 Lightning Damage','Leeches 9.42% of Physical Damage as Life','Generate 2 Glory when you Kill an Enemy','67% increased Attack Damage while Surrounded','+2 to Level of all Attack Skills'])
  const second=card('GALE BARB',564,['Physical Damage: 66-122','Elemental Damage: 18-34, 2-59','Critical Hit Chance: 5.00%','Attacks per Second: 1.45','Item Level: 83','Requires: Level 79, 82 Str, 102 Dex','Ignites you inflict deal Damage 18% faster','54% increased Physical Damage','Adds 2 to 59 Lightning Damage','+606 to Accuracy Rating','Gain 45 Mana per Enemy Killed','20% of Skill Mana Costs Converted to Life Costs','+2 to Level of all Attack Skills'])
  const weapons=[...first,...second]
  const target=(y,positioned=weapons)=>globalThis.orbQuery({league,positioned,pointer:{x:289,y},options:{all:true}})
  for(const [a,b,base] of [['Keeper of the','Arc','Spiritbone Crown'],['Decree of','Loyalty','Ancient Mail']]) {
    const wrapped=await from([a,b,base,'+25% to Lightning Resistance'])
    assert.equal(wrapped.body.query.name,a+' '+b)
    assert.equal(wrapped.body.query.type,base)
  }
  const top=await target(240)
  const bottom=await target(650)
  assert.ok(top.screenText.includes('HONOUR IMPALER\nMolten Shortsword'))
  assert.ok(bottom.screenText.includes('GALE BARB\nMolten Shortsword'))
  assert.equal(top.unknown,0)
  assert.equal(bottom.unknown,0)
  // The trade site shows a second column with the currency asked for the weapon.
  const site=first.map(l=>({...l,text:l.text.toUpperCase()}))
  const price=[pos('CHAOS ORB',917,306,86,13),pos('FEE: 66.111',889,348,104,13),
    pos('Listed 21 hours ago',908,385,146,13)]
  const tradeCard=await target(240,[...site,...price])
  assert.ok(tradeCard.screenText.includes('HONOUR IMPALER\nMolten Shortsword'))
  assert.ok(tradeCard.screenText.includes('Requires: Level 79, 82 Str, 102 Dex'))
  assert.deepEqual(tradeCard.body,top.body)
  assert.ok((await scan(...price)).error)
  const priceAsCurrency=await globalThis.orbQuery({league,target:'Currency',positioned:[...site,...price],pointer:{x:930,y:311}})
  assert.ok(priceAsCurrency.error && !priceAsCurrency.body)
  assert.ok((await globalThis.orbQuery({league,target:'Items',positioned:[...site,...price],pointer:{x:289,y:240}})).screenText.includes('Molten Shortsword'))
  assert.ok((await scan(pos('1× Chaos Orb',917,306,86,13))).error)
  assert.ok((await scan(pos('1x Chaos Orb',917,306,86,13))).error)
  assert.ok((await scan(pos('CHAOS ORB',917,306,86,13),pos('Unit estimate',880,362,99,13))).error)
  assert.ok((await target(240,[...site.slice(0,4),price[0]])).error)
  const partialReq=await target(240,[...site.map(l=>({...l,text:l.text.replace('82 STR','8Z STP')})),...price])
  assert.equal(partialReq.unknown,1)
  assert.deepEqual(partialReq.body,top.body)
  const other=await target(240,[...site.slice(0,4),...currency])
  assert.ok(other.error)
  assert.equal((await scan(pos('CHAOS ORB',917,306,86,13),pos('Stack Size: 1/20',900,335,116,13))).body.query.type,'Chaos Orb')
  console.log('Trade OCR: uppercase requirements, missing properties, price column, genuine currency OK')
  const equipment = r=>r.body.query.filters.equipment_filters?.filters ?? {}
  const changeSpeed = speed=>target(240,first.map(l=>({...l,text:l.text.replace('1.45',speed)})))
  assert.equal(equipment(top).aps.min,1.45)
  assert.equal(equipment(bottom).aps.min,1.45)
  assert.equal(top.mods.find(m=>m.name.startsWith('Physical DPS')).min,'157')
  assert.equal(equipment(top).edps.min,100)
  const adjacent=await globalThis.orbQuery({league,target:'Currency',positioned:[pos('CHAOS ORB',250,180),pos('EXALTED ORB',250,215)]})
  assert.equal(adjacent.currencies.length,2)
  const split=weapons.map(l=>({...l,text:l.text.replace('18-34, 4-82','18-34 4-82')}))
  assert.equal(equipment(await target(240,split)).edps.min,100)
  assert.ok(!top.apsCorrected)
  for(const speed of ['145','1,45','1 45']) {
    const corrected=await changeSpeed(speed)
    assert.ok(corrected.apsCorrected)
    assert.deepEqual(corrected.body,top.body)
  }
  const bad=await changeSpeed('1450')
  assert.ok(!equipment(bad).aps && !equipment(bad).dps)
  const partial=await target(240,first.map(l=>({...l,text:l.text.replace('1.45','145').replace('18-34, 4-82','18-34')})))
  assert.equal(equipment(partial).edps.min,37)
  assert.equal(top.similar,undefined)
  assert.deepEqual((await globalThis.orbQuery({league,text:top.screenText,options:{all:true}})).body,top.body)
  assert.ok(!(await globalThis.orbQuery({league,text:top.screenText,enabled:[0]})).similar)
  console.log('OCR: decimal APS, section boundaries and EE2 weapon filters OK')
  assert.ok(top.screenText.includes('48% increased Physical Damage') && !top.screenText.includes('54%'))
  assert.ok(bottom.screenText.includes('54% increased Physical Damage') && !bottom.screenText.includes('48%'))
  assert.ok(!top.screenText.includes('CHAOS') && !bottom.screenText.includes('CHAOS'))
  assert.ok(top.body.query.stats[0].filters.some(f=>!f.disabled))
  assert.equal((await target(95)).ambiguous,true)
  assert.ok((await scan(pos('-B/O 1 CHAOS',245,116,95,13))).error)
  assert.ok((await scan(pos('1 Chaos Orb',245,116,95,13))).error)
  assert.ok((await scan(pos('B/O 1 CHAOS ORB',245,116,95,13))).error)
  assert.equal((await scan(pos('CHAOS ORB',245,116,95,13),pos('Stack Size: 1/20',245,144,106,13))).body.query.type,'Chaos Orb')
  console.log('OCR: stacked swords, missing icons, prices excluded, valid currency OK')
  console.log('Positioned OCR: header pairs, column isolation, gap cutoff and ambiguity OK')
  assert.equal((await from([...ring,'+19% UNRECOGNIZED STAT'])).unknown,1)
  assert.ok((await from(ring.slice(0,4))).error)
  assert.ok((await from(['CHAT','RANDOM TEXT'])).error)
  assert.ok((await from(ring,['EXALTED ORB','STACK SIZE: 1/20'])).error)
  assert.equal((await from(['EXALTED ORB','STACK SIZE: 1/20'])).body.query.type,'Exalted Orb')
  assert.equal((await from(['THE ETERNAL SPARK','CRYSTAL FOCUS','+25% TO LIGHTNING RESISTANCE'])).body.query.name,'The Eternal Spark')
  assert.equal((await from(['WAYSTONE (TIER 14)','MONSTER LEVEL: 78'])).body.query.filters.map_filters.filters.map_tier.min,14)
  for (const name of ['Ancient Crisis Fragment','Faded Crisis Fragment','Weathered Crisis Fragment','Primary Calamity Fragment','Twilight Reliquary Key','Cryptic Key']) {
    const found=await globalThis.orbQuery({league,target:'Currency',lines:[[name.toUpperCase(),'Stack Size: 1/10']]})
    assert.ok(found.screenText?.includes(name),name)
  }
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
