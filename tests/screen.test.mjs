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
  const chatRuby=await orbQuery({league,target:'Items',grouped:true,pointer:{x:229,y:760},
    positioned:['VIVID RUIN','RUBY','JEWEL: ITEM LEVEL 80','YOU CANNOT BE HINDERED',
      '11(8-12)% INCREASED ATTACK DAMAGE','11(8-12)% INCREASED MELEE DAMAGE',
      '12(12-18)% INCREASED TOTEM PLACEMENT SPEED','BANNER SKILLS HAVE 24(16-24)% INCREASED DURATION',
      'CORRUPTED','player: Vivid Ruin, Ruby'].map((text,i)=>({text,x:359-text.length*5,
        y:[431,454,492,523,554,575,598,621,652,753][i],w:text.length*10,h:17}))})
  assert.match(chatRuby.screenText,/VIVID RUIN\nRuby/)
  assert.match(chatRuby.screenText,/Item Level: 80/)
  assert.ok(chatRuby.body.query && chatRuby.mods.some(m=>m.name.includes('Melee Damage')))
  assert.ok(!chatRuby.screenText.includes('player:'))
  const magic=await globalThis.orbQuery({league,target:'Items',pointer:{x:1410,y:627},positioned:raiment.map((text,i)=>({text,x:1418-text.length*5,y:[408,446,468,499,531,562][i],w:text.length*10,h:16}))})
  assert.ok(magic.screenText.includes('Rarity: Magic\nIncandescent Flowing Raiment'))
  assert.ok(magic.screenText.includes('Energy Shield: 239') && magic.screenText.includes('+86 to maximum Energy Shield'))
  assert.ok(magic.mods.some(m=>m.name.includes('Mana Regeneration') && m.min==='43'))
  assert.equal(magic.body.query.filters.type_filters.filters.category.option,'armour.chest')
  const ritual=await from(['> LIGURIUM TALISMAN gE','Lapis AMULET ~~','VAAL AMULET','REQUIRES: LEVEL 35',
    'N GRANTS SKILL: LEVEL 18 SELF SACRIFICE','+11 TO INTELLIGENCE','+30 TO MAXIMUM ENERGY SHIELD',
    '+33 TO SPIRIT','+22 TO INTELLIGENCE','LIFE REGENERATION IS APPLIED TO ENERGY SHIELD INSTEAD',
    'Cost','1,425xX ¥ TRIBUTE','+90 to maximum Life'])
  assert.match(ritual.screenText,/Ligurium Talisman\nLapis Amulet/)
  assert.match(ritual.screenText,/Grants Skill: Level 18 Self Sacrifice/)
  assert.doesNotMatch(ritual.screenText,/Tribute|maximum Life/i)
  verify(await from(ring))
  verify(await from(['Doom Loop Ruby Ring','Item Level: 78','+98 to maximum Life +37% to Cold Resistance']))
  verify(await from(['Doom Loop','Ruby Rlng','Item Level: 78','+98 to maximum Life','+37% to Cold Resistance']))
  assert.equal((await from(['Exalted Orb Stack Size: 1/20'])).body.query.type,'Exalted Orb')
  assert.equal((await from(['THE ETERNAL SPARK CRYSTAL FOCUS','+25% TO LIGHTNING RESISTANCE'])).body.query.name,'The Eternal Spark')
  assert.ok((await from(['CHAT','RANDOM TEXT','+44% to Lightning Resistance'])).error)
  assert.ok((await from(['Doom Loop','Ruby RIng','+98 to maximum Life','+37% to Cold Resistance'],['Exalted Orb'])).error)
  const pos=(text,x,y,w=230,h=28)=>({text,x,y,w,h})
  const column=ring.map((text,i)=>pos(text,355,180+i*45))
  const levelGem=await globalThis.orbQuery({league,grouped:true,lines:[['FIREBALL','SPELL','LEVEL: 14','REQUIRES: LEVEL 50']]})
  assert.deepEqual(levelGem.body.query.filters.misc_filters.filters.gem_level,{min:14,max:14})
  const staffLevels=await globalThis.orbQuery({league,grouped:true,text:`Item Class: Staves
Rarity: Rare
Morbid Post
Gelid Staff
--------
Grants Skill: Level 14 Freezing Shards
--------
Item Level: 67
--------
Gain 29% of Damage as Extra Fire Damage
Gain 37% of Damage as Extra Lightning Damage
+1 to Level of all Cold Spell Skills
Gain 18 Life per enemy killed
`})
  for(const [id,n] of [['skill.freezing_shards',14],['explicit.stat_2254480358',1]]){
    const value=staffLevels.body.query.stats[0].filters.find(s=>s.id===id).value
    assert.deepEqual([value.min,value.max],[n,n])
  }
  const recipeRows=[pos("1x Farrul's Rune of the Chase",281,200,245,16),
    pos("FARRUL'S RUNE OF THE CHASE",653,69,279,18),pos("RUNE",771,110,43,14),
    pos("LIMITED TO:",737,132,90,14),pos("REQUIRES: LEVEL 50",715,162,160,14),
    pos("ABYSSAL CUIRASS",725,464),pos("MASKED GREATHELM",685,580)]
  for(const target of ['Items','Currency']){
    const hit=await globalThis.orbQuery({league,target,positioned:recipeRows,pointer:{x:340,y:206}})
    assert.ok(hit.screenText?.includes("Farrul's Rune of the Chase"))
  }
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
  for (const name of JSON.parse(readFileSync('engine/trade-catalog.json','utf8')).commodities) {
    const found=await globalThis.orbQuery({league,target:'Currency',lines:[[name.toUpperCase(),'Stack Size: 1/10']]})
    assert.ok(found.screenText?.includes(name),name)
    if(name.endsWith(' Wombgift')) assert.equal(found.body.query.type,name)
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
  const aligned=rows=>rows.map(([text,x,y,w,h])=>({text,x,y,w,h}))
  const gloves=aligned([
    ["BRAMBLE CLUTCHES",995,9,186.5,17],
    ["COMMANDER GAUNTLETS",965.5,32,243.5,17],
    ["GLOVES",1059,70,58.5,14],
    ["QUALITY: +18%",1030,92,117,16.5],
    ["ARMOUR: 111",1033,115,106,14],
    ["EVASION RATING: 100",1003.5,137,170.5,14],
    ["REQUIRES: LEVEL 70, 48 STR, 48 DEX",949,167.5,278,16.5],
    ["+12 TO DEXTERITY",1017.5,199,140.5,14],
    ["ADDS 2 TO 44 LIGHTNING DAMACE TO ATTACKS",901,229.5,373,15.5],
    ["+146 TO MAXIMUM LIFE",994,252,187,15],
    ["+117 TO MAXIMUM MANA",985,275,206,15],
    ["+33% TO FIRE RESISTANCE",986,297,203,15],
    ["GAIN 44 MANA PER ENEMY KILLED",952.5,319,268.5,15],
    ["+39% TO COLD RESISTANCE",980.5,342,213.5,15]
  ])
  const enhanced=aligned([
    ["+12 TO DEXTERITY",1017.5,199,140.5,14],
    ["ADDS 2 TO 44 LIGHTNING DAMAGE TO ATTACKS",901,229.5,373,15.5],
    ["+146 TO MAXIMUM LIFE",993.5,251.5,187,15.5],
    ["+117 TO MAXIMUM MANA",984.5,275,206.5,15],
    ["+33% TO FIRE RESISTANCE",985.5,296.5,203,16],
    ["GAIN 44 MANA PER ENEMY KILLED",952,318.5,269,16],
    ["+39% TO COLD RESISTANCE",980.5,341.5,213.5,16]
  ])
  for(const positioned of [gloves,gloves.slice(0,8),gloves.map(l=>l.y>220?{...l,text:'????'}:l)]) {
    const g=await globalThis.orbQuery({league,positioned,enhanced,target:'Items'})
    assert.equal(g.unknown,0)
    assert.ok(g.screenText.includes('Rarity: Rare'))
    assert.equal(g.mods.filter(m=>m.tag==='explicit').length,7)
    assert.ok(g.screenText.includes('+39% to Cold Resistance'))
  }
  const normal=await from(['COMMANDER GAUNTLETS','GLOVES','ARMOUR: 111','EVASION RATING: 100'])
  assert.ok(normal.screenText.includes('Rarity: Normal'))
  const white=await from(['PEARLESCENT AMULET','AMULET','REQUIRES: LEVEL 30','+10% TO ALL ELEMENTAL RESISTANCES'])
  assert.match(white.screenText,/Rarity: Normal\nPearlescent Amulet/)
  assert.match(white.screenText,/\+10% to all Elemental Resistances \(implicit\)/)
  assert.equal(white.body.query.type,'Pearlescent Amulet')
  assert.equal(white.body.query.filters.type_filters.filters.rarity.option,'normal')
  assert.ok((await from(['PEARLESCENT AMULET'])).error)
  const whiteRing=await from(['RUBY RING','RING','+25% TO FIRE RESISTANCE'])
  assert.match(whiteRing.screenText,/\+25% to Fire Resistance \(implicit\)/)
  assert.equal(whiteRing.body.query.type,'Ruby Ring')
  const coat=await from(['BRISKWRAP','RHOAHIDE COAT','BODY ARMOUR','EVASION RATING: 200',
    '+35 TO DEXTERITY','100% INCREASED EVASION RATINC','+30% TO COLD RESISTANCE',
    'CONSUME A CORPSE IN YOUR PRESENCE EVERY 3 SECONDS',
    '50% CHANCE TO GAIN A FRENZY CHARGE','WHEN YOU CONSUME A CORPSE'])
  assert.ok(coat.screenText.includes('Rarity: Unique'))
  assert.equal(coat.mods.length,5)
  assert.equal(coat.unknown,0)
  const advanced=['BROOD COAT','UTZAAL CUIRASS','RELIC | BOOYARMOUR: ITEM LEVEL 82',
    'QUALITY: +20%','ARMOUR: 2591','REQUIRES: LEVEL 75, 121 STR',
    '21(15-25)% INCREASED ARMOUR','36% INCREASED ARMOUR, EVASION AND ENERGY SHIELD',
    '31(30-40)% INCREASED STUN THRESHOLD','+205(191-221) TO ARMOUR','75(68–79)% INCREASED ARMOUR',
    '+90(76-95) TO ARMOUR','+29(26-30)% TO LIGHTNING RESISTANCE','+34(31-35)% TO FIRE RESISTANCE',
    '11.1(9.1-13) LIFE RECENERATION PER SECOND','CORRUPTED']
  const alt=await from(advanced)
  const tiered=await from(advanced.flatMap(line=>line.startsWith('+29(')?['Suffix Modifier (Tier: 3)',line]:[line]))
  assert.equal(tiered.mods.find(m=>m.name==='#% to Lightning Resistance').tiers,'T3')
  const side=advanced.map((text,i)=>({text:text.replace('+29(26-30)','+29'),x:150,y:i*22,w:200,h:16}))
  side.push({text:'S3',x:52,y:side.find(r=>r.text.startsWith('+29')).y,w:22,h:16})
  const sideQuery=await globalThis.orbQuery({league,positioned:side})
  assert.equal(sideQuery.mods.find(m=>m.name==='#% to Lightning Resistance').tiers,'T3')
  assert.equal(sideQuery.mods.find(m=>m.name==='#% to Fire Resistance').tiers,undefined)
  assert.equal(alt.unknown,0)
  const boundsOf=(q,name)=>{const m=q.mods.find(m=>m.name===name);return [m.roll,m.low,m.high]}
  const gaze=await globalThis.orbQuery({league,grouped:true,text:`Item Class: Amulets
Rarity: Unique
The Everlasting Gaze
Azure Amulet
--------
Item Level: 83
--------
28(20-30)% increased Mana Regeneration Rate (implicit)
--------
5.6(4-6) Life Regeneration per second
53(40-60)% increased Mana Regeneration Rate
Gain 4(4-6)% of maximum Mana as Extra maximum Energy Shield
Zealot's Oath
+46(40-60) to maximum Mana
`})
  assert.deepEqual(gaze.mods.filter(m=>m.name.includes('Mana Regeneration')).map(m=>[m.tag,m.roll,m.low,m.high]),
    [['implicit',28,20,30],['explicit',53,40,60]])
  assert.deepEqual(boundsOf(gaze,'# Life Regeneration per second'),[5.6,4,6])
  assert.equal(gaze.mods.find(m=>m.name.includes('Life Regeneration')).decimalRoll,true)
  assert.deepEqual(boundsOf(gaze,'Item Level: #'),[83,undefined,undefined])
  assert.deepEqual(boundsOf(alt,'#% to Lightning Resistance'),[29,26,30])
  assert.deepEqual(boundsOf(alt,'# Life Regeneration per second'),[11.1,9.1,13])
  assert.deepEqual(boundsOf(alt,'# to Armour'),[295,267,316])
  assert.deepEqual(boundsOf(alt,'Armour: #'),[2591,undefined,undefined])
  const positionedAlt=await globalThis.orbQuery({league,positioned:advanced.map((text,i)=>({text,x:150,y:i*22,w:200,h:16}))})
  assert.deepEqual(boundsOf(positionedAlt,'#% to Lightning Resistance'),[29,26,30])
  assert.equal(alt.screenText.split('--------').at(-2).trim().split('\n').length,9)
  assert.ok(alt.screenText.includes('11.1 Life Regeneration per second'))
  assert.ok(alt.screenText.includes('+29% to Lightning Resistance'))
  assert.ok(alt.screenText.includes('Item Level: 82'))
  assert.ok(alt.screenText.includes('Corrupted'))
  assert.deepEqual(alt.body,(await from(advanced.map(l=>l.replace(/\([^)]+\)/g,'')))).body)
  for(const [name,base] of [["Kalandra's Touch","Ring"],["Mageblood","Utility Belt"],["Briskwrap","Rhoahide Coat"]]) {
    const found=await from([name.toUpperCase(),base.toUpperCase(),'ITEM LEVEL: 80'])
    assert.equal(found.body.query.name,name)
  }
  const tagged=await globalThis.orbQuery({league,grouped:true,options:{all:true},positioned:advanced.map((text,i)=>({text,x:150,y:i*22,w:200,h:16,augment:i===6||i===7}))})
  assert.ok(tagged.mods.some(m=>m.tag==='rune' && m.roll===36))
  assert.ok(tagged.mods.some(m=>m.tag==='enchant' && m.roll===21))
  assert.ok(tagged.mods.some(m=>m.tag==='explicit' && m.roll===75))
  assert.ok(tagged.mods.some(m=>m.name==='Item Level: #' && m.roll===82))
  const clippedCoat=['BRISKWRAP','RHOAHIDE COAT','EZOMYTE BODY ARMOUR','EVASION RATING: 314',
    'REQUIRES: LEVEL 22, 37 DEX','87% INCREASED EVASION RATING','+29 TO DEXTERITY',
    '+300/0 TO COLD RESISTANCE','GAIN DEFLECTION RATING EQUAL TO 28% OF EVASIO',
    'CONSUME A CORPSE IN YOUR PRESENCE EVERY 3 SE',"F'50/o CHANCE TO GAIN A FRENZY CHARGE WHEN YOU CONS",
    'GAIN 3 LIFE FIASk CHARGES WHEN YOU CONSUME A','• N 1 MANA FLASK CHARGES WHEN YOU CONSUME']
  const recovered=await from(clippedCoat)
  assert.equal(recovered.mods.length,7)
  assert.deepEqual(recovered.unread,['#% chance to gain a Frenzy Charge when you Consume a Corpse'])
  assert.ok(!recovered.screenText.includes('Frenzy'))
  clippedCoat[10]='25% CHANCE TO GAIN A FRENZY CHARGE WHEN YOU CONSUME A CORPSE'
  const full=await from(clippedCoat)
  assert.equal(full.mods.length,8)
  assert.equal(full.unknown,0)
  const longRows=['DOOM LOOP','RUBY RING',...Array(105).fill('+1 TO DEXTERITY'),'+22 TO MAXIMUM LIFE']
    .map((text,i)=>({text,x:150,y:i*22,w:200,h:16}))
  const longResult=await globalThis.orbQuery({league,positioned:longRows})
  assert.equal(longResult.screenText.match(/to Dexterity/g).length,105)
  assert.ok(longResult.screenText.includes('+22 to maximum Life'))

  // GFN sword: right-hand range starts above the label, and OCR fuses "5 TO".
  const weaponRows=[
    ["AGONY SCALPEL",366.5,9,148.5,17],
    ["KALGUURAN SHORTSWORD",316.5,32,249.5,17],
    ["ONE HAND SWORD",364,70,152,14],
    ["QUALITY: +20%",382,92,117,16.5],
    ["PHYSICAL DAMAGE: 42-89",341,115,199,15],
    ["6-213",538.5,136.5,41,15.5],
    ["ELEMENTAL DAMAGE: 90-135,",303.5,137,228.5,16],
    ["CRITICAL HIT CHANCE: 6.00%",324,159,233,14],
    ["ATTACKS PER SECOND: 1.50",335,182,211.5,15],
    ["REQUIRES: LEVEL 73, 76 STR, 92 DEX",302.5,212.5,277.5,16.5],
    ["ADDS 1 TO 30 LIGHTNING DAMACE",301.5,243.5,275.5,16],
    ["GAIN 35 LIFE PER ENEMY KILLED",315,265.5,250,15.5],
    ["+1 TO MAXIMUM SOCKETS",338,297,205,14],
    ["ADDS 90 TO 135 FIRE DAMACE",319.5,328,238.5,15],
    ["ADDS STO 183 LIGHTNING DAMACE",298,349.5,284,15.5],
    ["LEECHES 6.34% OF PHYSICAL DAMAGE AS MANA",254.5,372.5,372.5,15.5],
    ["GAIN 14 MANA PER ENEMY KILLED",305.5,395,268.5,15.5],
    ["HITS WITH THIS WEAPON PENETRATE 24% FIRE RESISTANCE",205.5,416.5,470.5,15.5],
    ["+2 TO LEVEL OF ALL ATTACK SKILLS",307,438.5,268,14.5]
  ].map(([text,x,y,w,h])=>({text,x,y,w,h}))
  const damaged=weaponRows.map(l=>({...l,text:l.text.replace('PHYSICAL DAMAGE: 42-89','PHYSICAL DAMAC&42-8P')
    .replace('ATTACKS PER SECOND: 1.50','ATTACKS PERI SECONDi. 11,50')
    .replace('ELEMENTAL DAMAGE: 90-135','LEMENTAL DAMAGE: 90435')
    .replace('ADDS STO','DDS 5 TO')}))
  const enhancedWeapon=[{text:'PHYSICAL DAMAGE:',x:340,y:115,w:150,h:14},
    {text:'42-89',x:495,y:115,w:42,h:15},{text:'ATTACKS PER SECOND: 1.50',x:335,y:182,w:211,h:15}]
  const defaults={league,grouped:true,options:{all:true}}
  {
  const edge=weaponRows.map(l=>({...l,y:l.y-9,text:l.text.replace('KALGUURAN','LGUURAN').replace('REQUIRES:', 'UIRES:')}))
  const top=await globalThis.orbQuery({...defaults,positioned:edge,target:'Items'})
  assert.match(top.screenText,/Rarity: Rare\nAGONY SCALPEL\nKalguuran Shortsword/)
  assert.equal(top.totalDps,431.25)
  const wrapped=await globalThis.orbQuery({...defaults,lines:[ring.concat(
    '15% CHANCE WHEN YOU SPAWN A REMNANT FOR IT TO','BE A POWER CHARGE REMNANT INSTEAD')]})
  assert.ok(wrapped.mods.some(m=>m.name.includes('Power Charge Remnant instead') && m.roll===15))
  const incomplete=await globalThis.orbQuery({...defaults,lines:[ring.concat(
    '15% CHANCE WHEN YOU SPAWN A REMNANT FOR IT TO','+24% TO FIRE RESISTANCE')]})
  assert.ok(!incomplete.mods.some(m=>m.name.includes('Power Charge Remnant instead')))
  assert.ok(incomplete.mods.some(m=>m.name.includes('Fire Resistance') && m.roll===24))
  }
  const faded=weaponRows.map(l=>({...l,text:l.text.replace('QUALITY:', 'QUALITY;')
    .replace('ELEMENTAL DAMAGE: 90-135,','MENTAL DAMAGE: 90-135/')
    .replace('CRITICAL HIT CHANCE:', 'RITICAL HIT CHANCE:')}))
  const restored=await globalThis.orbQuery({...defaults,positioned:faded})
  assert.equal(restored.totalDps,431.25)
  assert.equal(restored.mods.find(m=>m.name==='Quality: #%').roll,20)
  assert.ok(restored.mods.some(m=>m.display==='Adds 90 to 135 Fire Damage'))
  const inspect=weaponRows.map(l=>({...l,text:l.text.replace('GAIN 14 MANA','GAIN 14(10-16) MANA')}))
  const ordinary=weaponRows.filter(l=>!l.text.includes('QUALITY'))
  const both=await globalThis.orbQuery({...defaults,positioned:ordinary,inspection:inspect})
  assert.deepEqual(boundsOf(both,'Gain # Mana per enemy killed'),[14,10,16])
  assert.equal(both.mods.find(m=>m.name==='Quality: #%').roll,20)
  const missing=ordinary.filter(l=>!l.text.includes('GAIN 14 MANA'))
  const merged=await globalThis.orbQuery({...defaults,positioned:missing,inspection:inspect})
  assert.deepEqual(boundsOf(merged,'Gain # Mana per enemy killed'),[14,10,16])
  assert.deepEqual(merged.body,both.body)
  const nativeSword=await globalThis.orbQuery({...defaults,text:both.screenText})
  assert.deepEqual(merged.body,nativeSword.body)
  const conflict=await globalThis.orbQuery({...defaults,positioned:missing,inspection:inspect.map(l=>({...l,text:l.text.replace('24% FIRE','25% FIRE')}))})
  assert.ok(!conflict.screenText.includes('Gain 14 Mana'))
  const different=await globalThis.orbQuery({...defaults,positioned:ordinary,inspection:inspect.map(l=>({...l,text:l.text.replace('AGONY SCALPEL','DOOM EDGE')}))})
  assert.equal(different.mods.some(m=>m.name==='Quality: #%'),false)
  const sorted=await globalThis.orbQuery({...defaults,positioned:damaged,enhanced:enhancedWeapon,target:'Items'})
  assert.equal(sorted.totalDps,431.25)
  assert.equal(sorted.unknown,0)
  assert.ok(sorted.mods.every(m=>m.enabled))
  assert.deepEqual(sorted.mods.map(m=>m.tag),[...Array(6).fill('property'),'rune','rune','implicit',...Array(6).fill('explicit')])
  assert.equal(sorted.body.query.filters.type_filters.filters.quality.min,20)
  const none=await globalThis.orbQuery({...defaults,options:{all:false,none:true},positioned:damaged,enhanced:enhancedWeapon})
  assert.ok(none.mods.length && none.mods.every(m=>!m.enabled))
  assert.equal(none.body.query.filters.type_filters.filters.quality,undefined)
  const exactBase=await globalThis.orbQuery({...defaults,text:sorted.screenText,fromScreenItem:true,options:{all:true,switches:{searchRelaxed:false}}})
  assert.equal(exactBase.body.query.type,'Kalguuran Shortsword')
  const runeIndex=sorted.mods.find(m=>m.tag==='rune' && m.name.includes('Lightning Damage')).index
  const edited=sorted.mods.map(m=>({index:m.index,enabled:m.index!==runeIndex,min:m.min==null?null:+m.min,max:m.max==null?null:+m.max}))
  const changed=await globalThis.orbQuery({...defaults,text:sorted.screenText,fromScreenItem:true,edits:edited})
  assert.deepEqual(changed.mods.filter(m=>!m.enabled).map(m=>m.name),['Adds # to # Lightning Damage'])
  const weapon=await globalThis.orbQuery({league,positioned:weaponRows,target:'Items'})
  assert.equal(weapon.unknown,0)
  assert.equal(weapon.mods.find(m=>m.name==='Total DPS: #').min,'431')
  assert.equal(weapon.mods.find(m=>m.name==='Elemental DPS: #').min,'333')
  assert.equal(weapon.mods.filter(m=>m.tag!=='property').length,9)
  const lightning=weapon.mods.filter(m=>m.name.includes('Lightning Damage'))
  assert.deepEqual(lightning.map(m=>m.tag),['rune','explicit'])
  assert.ok(lightning.every(m=>!m.enabled))
  const edits=weapon.mods.map(m=>({index:m.index,enabled:m.enabled,min:m.min==null?null:+m.min,max:m.max==null?null:+m.max}))
  const replay=()=>globalThis.orbQuery({league,text:weapon.screenText,fromScreenItem:true,edits})
  assert.deepEqual((await replay()).body,weapon.body)
  edits[lightning[0].index].enabled=true
  assert.ok((await replay()).body.query.stats[0].filters.some(f=>f.id.startsWith('rune.')&&!f.disabled))

  console.log('Tooltip, partial modifiers, unique, waystone, currency, ambiguity and rejection OK')
  process.exit(0)
} catch(e) { console.error(e); process.exit(1) }
