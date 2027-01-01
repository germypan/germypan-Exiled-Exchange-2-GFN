import catalog from './trade-catalog.json'
// Adapt the pinned EE2 parser and filter builders, not the Electron UI.
import { runeshapeRewards, mergeInspection, fromScreen, tooltipColumns, type PositionedLine, type Pointer } from './screen'
import { readCrops, type Crop } from './ocr'
import { init } from '@/assets/data'
import { parseClipboard, ItemCategory, ItemRarity } from '@/parser'
import { calculatedStatToFilter } from '@/web/price-check/filters/create-stat-filters'
import { createPresets } from '@/web/price-check/filters/create-presets'
import { apiToSatisfySearch } from '@/web/price-check/trade/common'
import { createTradeRequest, CATEGORY_TO_TRADE_ID } from '@/web/price-check/trade/pathofexile-trade'

import type { StatFilter } from '@/web/price-check/filters/interfaces'

type Edit = { index:number, enabled:boolean, min:number|null, max:number|null }
function editable(s:StatFilter) {
  return !!s.roll && s.statRef !== 'Only affects Passives in # Ring' &&
    s.tradeId[0] !== 'item.has_empty_modifier'
}
function affix(s:StatFilter) {
  if (s.tradeId[0].startsWith('item.')) return undefined
  const sources = s.sources?.map(x=>x.modifier.info.generation) ?? []
  const kind = sources[0]
  return (kind==='prefix'||kind==='suffix') && sources.every(x=>x===kind) ? kind : undefined
}

// Display the actual weapon DPS independently of editable EE2 trade thresholds.
function weaponDps(text:string) {
  const rate=text.match(/^Attacks per Second: ([\d.]+)/m)
  if(!rate) return
  const lines=[...text.matchAll(/^(?:Physical|Elemental|Chaos) Damage: (.+)$/gm)]
  if(!lines.length) return
  let sum=0
  for(const [,line] of lines) {
    for(const pair of line.replace(/\s*\(augmented\)/gi,'').split(/,\s*/)) {
      const match=pair.trim().match(/^(\d+)-(\d+)$/)
      if(!match) return
      sum+=Number(match[1])+Number(match[2])
    }
  }
  return Math.round(sum*Number(rate[1])*50)/100
}
function damageLabel(s:StatFilter,text:string) {
  if(!/^Adds # to # /i.test(s.text) || !s.roll) return
  const lines=text.split('\n').filter(l=>/^Adds \d+ to \d+ /i.test(l) &&
    /\(rune\)$/i.test(l)===(s.tag==='rune'||s.tag==='added-rune'))
  const matches=lines.map(l=>l.replace(/\s*\([a-z-]+\)$/i,'')).filter(l=>
    l.replace(/\d+/g,'#').toLowerCase()===s.text.toLowerCase())
  if(matches.length===1) return matches[0]
}
function tierLabel(s:StatFilter,observed?:{name:string,value:number,tier:number}[]) {
  function lookup(label:string,value?:number) {
    if(value==null) return
    const name=label.toLowerCase().replace(/[^a-z%#]/g,'')
    const matches=new Set(observed?.filter(r=>r.name===name && Math.abs(r.value-value)<.00001).map(r=>r.tier))
    if(matches.size===1) return [...matches][0]
  }
  const tiers=(s.sources??[]).map(x=>x.modifier.info.tier ??
    lookup(x.stat.translation.string,x.stat.roll?.value)).filter((t):t is number=>!!t && Number.isInteger(t) && t>0)
  const direct=lookup(s.text,s.roll?.value)
  if(!tiers.length && direct && s.tag==='explicit') tiers.push(direct)
  return tiers.length ? tiers.sort((a,b)=>a-b).map(t=>'T'+t).join(' + ') : undefined
}
function rollInfo(s:StatFilter, ranges?:{name:string,value:number,min:number,max:number}[]) {
  if(!s.roll || !Number.isFinite(s.roll.value)) return {}
  let value=s.roll.value
  const name=s.text.toLowerCase().replace(/[^a-z%#]/g,'')
  const observed=ranges?.filter(r=>r.name===name)??[]
  const native=s.sources?.map(x=>x.contributes).filter(r=>r && r.min<r.max)??[]
  const matching=observed.filter(r=>Math.abs(r.value-value)<=0.500001)
  const parts=matching.length===1 && s.sources?.length===1 ? matching : observed.length ? observed : native
  let bounds=s.roll.bounds
  if(!bounds && parts.length && parts.length===s.sources?.length) {
    const total=parts.reduce((sum,r)=>({min:sum.min+r!.min,max:sum.max+r!.max,value:sum.value+r!.value}),{min:0,max:0,value:0})
    if(Math.abs(total.value-value)<0.500001) {
      bounds=total
      value=Number(total.value.toFixed(5))
    }
  }
  if(bounds && bounds.min<bounds.max && bounds.min<=value && value<=bounds.max)
    return {roll:value,low:bounds.min,high:bounds.max,decimalRoll:!!s.roll.dp}
  return {roll:value}
}
let ready: Promise<void>
export async function run({inspection,grouped,enhanced,fromScreenItem,text, league, enabled, edits, crops, lines, raw, positioned, pointer, target, options}: {inspection?:PositionedLine[],grouped?:boolean,enhanced?:PositionedLine[],fromScreenItem?:boolean,options?:{switches?:Record<string,boolean>,none?:boolean,preset?:string,listing?:string,all?:boolean,range?:number,collapse?:boolean},target?:"Any"|"Items"|"Currency",pointer?:Pointer,positioned?:PositionedLine[],raw?:boolean, text:string, league:string, enabled?:number[], edits?:Edit[], crops?:Crop[], lines?:string[][]}) {
  if (raw) return (await readCrops(crops ?? [])).flat()
  await (ready ??= init('en'))
  let screen
  if (positioned) {
    const rewards=runeshapeRewards(positioned,pointer)
    if(rewards?.length) return {currencies:rewards}
    lines = tooltipColumns(positioned,pointer,enhanced)
  }
  if (lines || crops) {
    let candidates = (lines ?? await readCrops(crops!)).map(fromScreen).filter(x=>x!=null)
    if (target==='Currency') {
      // Respect an explicitly pointed weapon. Otherwise include every currency column.
      const coins=candidates.filter(c=>c.rarity==='Currency')
      if (!coins.length && candidates.length) return {error:'Use Items for equipment.',wrongTarget:true}
      if (coins.length) {
        const all=positioned && pointer ? tooltipColumns(positioned).map(fromScreen).filter(c=>c?.rarity==='Currency') : coins
        // Tesseract crops may overlap. Never count the same reading twice.
        const distinct=crops ? [...new Map(all.map(c=>[c!.text,c])).values()] : all
        if (distinct.length>1) return {currencies:distinct.map(c=>({name:c!.name,count:c!.count}))}
        candidates=coins
      }
    }
    if (new Set(candidates.map(x=>x.text)).size>1) return {error:'Multiple items. Point at one tooltip and press Ctrl+Alt+D again.',ambiguous:true}
    if (!candidates.length) return {error:'No reliable tooltip. Hover over the item and press Ctrl+Alt+D again.'}
    screen=candidates[0]
    // Resolve the pointed tooltip first. A shortcut must never select a different item
    // elsewhere on the screen just because its class matches the requested mode.
    const currency = screen.rarity==='Currency'
    if ((target==='Items' && currency && !catalog.runes.includes(screen.name)) || (target==='Currency' && !currency))
      return {error:'Wrong shortcut for this tooltip.',wrongTarget:true}
    // Never combine adjacent items. Require the exact parsed title, base,
    // rarity, and agreement on the visible rolls before using Alt metadata.
    if(!currency && inspection?.length) {
      const header=(s:string)=>s.split('--------')[0].trim().toLowerCase()
      const other=tooltipColumns(inspection,pointer).map(fromScreen)
        .filter(c=>c && header(c.text)===header(screen!.text))
      if(other.length===1 && other[0]) {
        mergeInspection(screen,other[0])
      }
    }
    text=screen.text
  }
  if (!text.startsWith("Item Class: ") || !text.includes("\nRarity: ")) return {error:"Incomplete item text."}
  let parsed
  try { parsed=parseClipboard(text) } catch { /* try the exact trade title */ }
  const single=text.split(/\r?\n--------/)[0].split(/\r?\n/)
  if (!parsed?.isOk() || (single.length===3 && catalog.items.some(e=>e.category==='wombgift' && e.type===single[2]))) {
    const [,rarity,...title]=text.split(/\r?\n--------/)[0].split(/\r?\n/)
    const type=title.at(-1)
    const name=title.length===2 && rarity==='Rarity: Unique' ? title[0] : undefined
    if(type && (title.length===1 || name) &&
       (catalog.commodities.includes(type) || catalog.items.some(e=>!e.disc && e.type===type && e.name===name)))
      return {body:{query:{status:{option:'any'},type,name,stats:[{type:'and',filters:[]}]},sort:{price:'asc'}},
        mods:[],unknown:0,listing:'any',screenText:screen?.text,catalogOnly:true}
  }
  if (!parsed?.isOk()) return {error:'Unrecognized item. Set PoE2 to English and press Ctrl+Alt+D.'}
  const item = parsed._unsafeUnwrap()
  // Only a standalone gem's Level line, never Requires or Item Level.
  if(grouped && /^Rarity: Gem\r?$/m.test(text)) {
    const level=Number(text.match(/^Level:\s*(\d{1,2})\b/im)?.[1])
    if(level>0 && level<=40) item.gemLevel=level
  }
  const listing=options?.listing ?? 'securable'
  const range=options?.range ?? 10
  if(!['securable','available','online','any'].includes(listing) ||
     !Number.isInteger(range) || range<0 || range>100) return {error:'Invalid search options.'}
  const {presets, active} = createPresets(item, {
    league, currency:null, listingType:listing as 'securable'|'available'|'online'|'any', collapseListings:options?.collapse===false?'app':'api',
    activateStockFilter:false, useEn:true, searchStatRange:range, defaultAllSelected:options?.all===true
  })
  const preset=presets.find(p=>p.id===(options?.preset ?? active))
  if(!preset) return {error:'Preset unavailable. Reset the search.'}
  const {filters, stats}=preset
  const ee2=grouped && options?.all===false && !options?.none
  // CheckedItem.vue initial search policy. Keep manual and bulk paths separate.
  const autoSearch=item.rarity===ItemRarity.Unique || item.category===ItemCategory.HeistBlueprint ||
    item.category===ItemCategory.SanctumRelic || item.category===ItemCategory.Charm ||
    !CATEGORY_TO_TRADE_ID.has(item.category!) || item.isUnidentified || !!item.isVeiled
  // Expose the switches supported by this particular EE2 preset. Keep
  // non-applicable fields absent and let its request builder resolve conflicts.
  const switches:Record<string,boolean>={}
  if(grouped) {
    for(const key of ['searchRelaxed','rarity','foil','unidentified','veiled','ultimatumHint','mirrored','sanctified','awardedAscendancyPoints'] as const) {
      const field=filters[key]
      if(!field) continue
      const choice=options?.switches?.[key]
      if(typeof choice==='boolean') field.disabled=!choice
      switches[key]=!field.disabled
    }
    if(filters.corrupted) {
      const key=filters.corrupted.value?'corrupted':'uncorrupted'
      switches[key]=options?.switches?.[key]??(!filters.corrupted.value || !!filters.corrupted.exact)
      if(switches[key] && (!ee2 || options?.switches?.[key]===true)) filters.corrupted.exact=true
      else if(options?.switches?.[key]===false) delete filters.corrupted
    }
    if(filters.fractured?.value===false) {
      switches.notFractured=options?.switches?.notFractured??true
      if(!switches.notFractured) delete filters.fractured
    }
  }
  // EE2 can return display-only stats with no Trade identifier (e.g. linked jewels).
  // Never send those rows to the request builder or let them block valid filters.
  for(let i=stats.length-1;i>=0;i--) if(!stats[i].tradeId?.[0]) stats.splice(i,1)
  // EE2's duplicate counter requires a Legacy entry. A missing OCR line
  // must not abort the unique name search.
  if(item.info.refName==='Mageblood' && !stats.some(s=>s.statRef.startsWith('Legacy of'))) {
    const idx=stats.findIndex(s=>s.tradeId[0]==='item.duplicates')
    if(idx>=0) stats.splice(idx,1)
  }
  const original=new Set(stats)
  // Keep the EE2 DPS preset intact while exposing individual OCR damage rolls.
  if((grouped || screen || fromScreenItem) && item.statsByType.length) {
    for(const mod of item.statsByType) {
      const s=calculatedStatToFilter(mod,Math.min(2,range),item)
      if(s.tradeId?.length && !stats.some(x=>x.tradeId[0]===s.tradeId[0]))
        stats.push({...s,disabled:true})
    }
  }
  // Item-level filters live outside EE2's modifier list. Keep them out of
  // the trade stat group and map their edits to the corresponding EE2 fields.
  const fields=new Map<StatFilter,{key:string,group:string,field:string}>()
  if(grouped) {
    const details=(key:string,name:string,value:number|undefined,group:string,field:string)=>{
      const source=(filters as any)[key]
      const actual=value??source?.value
      if(!Number.isFinite(actual) || actual<=0) return
      const row={text:name,statRef:name,tag:'property',tradeId:['meta.'+key],sources:[],
        disabled:ee2 ? (!source || !!source.disabled) : source?.disabled??true,roll:{value:actual,min:source?.value??actual,max:source?.max}} as StatFilter
      fields.set(row,{key,group,field})
      stats.push(row)
    }
    details('quality','Quality: #%',item.quality,'type_filters','quality')
    details('itemLevel','Item Level: #',item.itemLevel,'type_filters','ilvl')
    details('augmentSockets','Augment Sockets: #',item.augmentSockets?.current,'equipment_filters','rune_sockets')
    details('socketNumber','Gem Sockets: #',item.gemSockets?.number,'misc_filters','gem_sockets')
    details('unidentifiedTier','Unidentified Tier: #',undefined,'misc_filters','unidentified_tier')
    details('gemLevel','Gem Level: #',item.gemLevel,'misc_filters','gem_level')
    details('mapTier','Waystone Tier: #',undefined,'map_filters','map_tier')
    if(!filters.awardedAscendancyPoints)
      details('areaLevel','Area Level: #',item.areaLevel,'misc_filters','area_level')

    for(const s of stats) {
      if(ee2 || !s.roll || !Number.isInteger(s.roll.value) || s.roll.value<1) continue
      const bonus=/# to (?:the )?level of .*?(skills?|gems?)\b/i.test(s.text)
      if(!bonus && fields.get(s)?.key!=='gemLevel' && !(s.tag==='skill' && /level #/i.test(s.text))) continue
      s.roll.min=s.roll.max=s.roll.value
      if(!options?.none) s.disabled=false
    }
    const classes=['property','rune','enchant','implicit','explicit','variant','corrupted','pseudo']
    const rank=(s:StatFilter)=>{
      const tag=s.tag==='added-rune'?'rune':s.tag??'explicit'
      const index=classes.indexOf(tag)
      return index<0?classes.length:index
    }
    if(!ee2) stats.sort((a,b)=>rank(a)-rank(b)||String(a.tag).localeCompare(String(b.tag)))
    if(options?.none) for(const stat of stats) stat.disabled=true
    else if(options?.all) for(const stat of stats) stat.disabled=false
  }
  // Match EE2 CheckedItem: Instant listings for equipment, Online for bulk.
  if(apiToSatisfySearch(item,stats.filter(s=>!fields.has(s)),filters)==='bulk') filters.trade.listingType='online'
  if (enabled) stats.forEach((s,i)=>s.disabled = !enabled.includes(i))
  if(ee2 && edits?.length===stats.length && edits.every((e,i)=>{
    const s=stats[i]
    return e.index===i && e.enabled===!s.disabled && (!editable(s) ||
      (e.min===(s.roll?.min??null) && e.max===(s.roll?.max??null)))
  })) edits=undefined
  if (edits) {
    if (!Array.isArray(edits) || edits.length !== stats.length) return {error:'Filters changed. Reset and try again.'}
    for (const [i,s] of stats.entries()) {
      const edit = edits[i]
      if (!edit || edit.index!==i || typeof edit.enabled!=='boolean') return {error:'Invalid filter selection.'}
      s.disabled = !edit.enabled
      if (!editable(s)) continue
      const {min,max} = edit
      if ([min,max].some(v=>v!==null && !Number.isFinite(v)) || (min!==null && max!==null && min>max))
        return {error:'Invalid range. Check Min and Max.'}
      s.roll!.min = min ?? undefined
      s.roll!.max = max ?? undefined
    }
  }
  if(screen?.affixes && !stats.length && !item.info.map && !item.info.unique)
    return {error:'No reliable modifiers. Try a larger tooltip.'}
  const body=createTradeRequest(filters,stats.filter(s=>!fields.has(s) && (original.has(s) || !s.disabled)),item)
  for(const [row,{group,field}] of fields) {
    if(ee2 && !edits) continue
    const groups=body.query.filters as any
    if(row.disabled) {
      if(groups[group]?.filters) delete groups[group].filters[field]
      continue
    }
    if(!edits && field!=='gem_level' && groups[group]?.filters?.[field]) continue
    const bucket=groups[group]??={filters:{}}
    bucket.filters[field]={min:row.roll?.min,max:row.roll?.max}
  }
  return {
    body,switches,autoSearch,
    presets:presets.map(p=>p.id), active:preset.id, listing:filters.trade.listingType,
    mods:stats.map((s,i)=>({index:i,name:s.text,display:damageLabel(s,text),enabled:!s.disabled,editable:editable(s),
      tradeId:s.tradeId?.length===1?s.tradeId[0]:undefined,
      ...rollInfo(s,screen?.ranges),tiers:tierLabel(s,screen?.tiers),tag:s.tag,affix:affix(s),min:s.roll?.min?.toString(),max:s.roll?.max?.toString()})),
    totalDps:grouped ? weaponDps(text) : undefined,screenText:screen?.text,unread:screen?.unread,apsCorrected:screen?.apsCorrected,
    unknown:item.unknownModifiers.length+(screen?.missed??0)
  }
}
