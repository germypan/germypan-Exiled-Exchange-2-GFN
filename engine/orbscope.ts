// Adapt the pinned EE2 parser and filter builders, not the Electron UI.
import { fromScreen, tooltipColumns, type PositionedLine, type Pointer } from './screen'
import { readCrops, type Crop } from './ocr'
import { init } from '@/assets/data'
import { parseClipboard } from '@/parser'
import { calculatedStatToFilter } from '@/web/price-check/filters/create-stat-filters'
import { createPresets } from '@/web/price-check/filters/create-presets'
import { apiToSatisfySearch } from '@/web/price-check/trade/common'
import { createTradeRequest } from '@/web/price-check/trade/pathofexile-trade'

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
function rollInfo(s:StatFilter, ranges?:{name:string,value:number,min:number,max:number}[]) {
  if(!s.roll || !Number.isFinite(s.roll.value)) return {}
  let value=s.roll.value
  const name=s.text.toLowerCase().replace(/[^a-z%#]/g,'')
  const observed=ranges?.filter(r=>r.name===name)??[]
  const native=s.sources?.map(x=>x.contributes).filter(r=>r && r.min<r.max)??[]
  const parts=observed.length ? observed : native
  let bounds=s.roll.bounds
  if(!bounds && parts.length && parts.length===s.sources?.length) {
    const total=parts.reduce((sum,r)=>({min:sum.min+r!.min,max:sum.max+r!.max,value:sum.value+r!.value}),{min:0,max:0,value:0})
    if(Math.abs(total.value-value)<0.500001) {
      bounds=total
      value=Number(total.value.toFixed(5))
    }
  }
  if(bounds && bounds.min<bounds.max && bounds.min<=value && value<=bounds.max)
    return {roll:value,low:bounds.min,high:bounds.max}
  return {roll:value}
}
let ready: Promise<void>
export async function run({grouped,enhanced,fromScreenItem,text, league, enabled, edits, crops, lines, raw, positioned, pointer, target, options}: {grouped?:boolean,enhanced?:PositionedLine[],fromScreenItem?:boolean,options?:{preset?:string,listing?:string,all?:boolean,range?:number,collapse?:boolean},target?:"Any"|"Items"|"Currency",pointer?:Pointer,positioned?:PositionedLine[],raw?:boolean, text:string, league:string, enabled?:number[], edits?:Edit[], crops?:Crop[], lines?:string[][]}) {
  if (raw) return (await readCrops(crops ?? [])).flat()
  await (ready ??= init('en'))
  let screen
  if (positioned) lines = tooltipColumns(positioned,pointer,enhanced)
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
    if ((target==='Items' && currency) || (target==='Currency' && !currency))
      return {error:'Wrong shortcut for this tooltip.',wrongTarget:true}
    text=screen.text
  }
  if (!text.startsWith("Item Class: ") || !text.includes("\nRarity: ")) return {error:"Incomplete item text."}
  const parsed = parseClipboard(text)
  if (!parsed.isOk()) return {error:'Unrecognized item. Set PoE2 to English and press Ctrl+Alt+D.'}
  const item = parsed._unsafeUnwrap()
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
  const original=new Set(stats)
  // Keep the EE2 DPS preset intact while exposing individual OCR damage rolls.
  if((screen || fromScreenItem) && item.statsByType.length) {
    for(const mod of item.statsByType) {
      const s=calculatedStatToFilter(mod,Math.min(2,range),item)
      if(s.tradeId?.length && !stats.some(x=>x.tradeId[0]===s.tradeId[0]))
        stats.push({...s,disabled:true})
    }
  }
  if(grouped) {
    const classes=['property','rune','implicit','explicit','variant','corrupted','pseudo']
    const rank=(s:StatFilter)=>{
      const tag=s.tag==='added-rune'?'rune':s.tag??'explicit'
      const index=classes.indexOf(tag)
      return index<0?classes.length:index
    }
    stats.sort((a,b)=>rank(a)-rank(b)||String(a.tag).localeCompare(String(b.tag)))
    if(options?.all) for(const stat of stats) stat.disabled=false
  }
  // Match EE2 CheckedItem: Instant listings for equipment, Online for bulk.
  if(apiToSatisfySearch(item,stats,filters)==='bulk') filters.trade.listingType='online'
  if (enabled) stats.forEach((s,i)=>s.disabled = !enabled.includes(i))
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
  return {
    body:createTradeRequest(filters,stats.filter(s=>original.has(s) || !s.disabled),item),
    presets:presets.map(p=>p.id), active:preset.id, listing:filters.trade.listingType,
    mods:stats.map((s,i)=>({index:i,name:s.text,enabled:!s.disabled,editable:editable(s),
      ...rollInfo(s,screen?.ranges),tag:s.tag,affix:affix(s),min:s.roll?.min?.toString(),max:s.roll?.max?.toString()})),
    totalDps:grouped ? weaponDps(text) : undefined,screenText:screen?.text,unread:screen?.unread,apsCorrected:screen?.apsCorrected,
    unknown:item.unknownModifiers.length+(screen?.missed??0)
  }
}
