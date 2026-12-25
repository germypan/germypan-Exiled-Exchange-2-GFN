// Adapt the pinned EE2 parser and filter builders, not the Electron UI.
import { fromScreen, tooltipColumns, type PositionedLine, type Pointer } from './screen'
import { readCrops, type Crop } from './ocr'
import { init } from '@/assets/data'
import { parseClipboard } from '@/parser'
import { createPresets } from '@/web/price-check/filters/create-presets'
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

let ready: Promise<void>
export async function run({text, league, enabled, edits, crops, lines, raw, positioned, pointer, target}: {target?:"Any"|"Items"|"Currency",pointer?:Pointer,positioned?:PositionedLine[],raw?:boolean, text:string, league:string, enabled?:number[], edits?:Edit[], crops?:Crop[], lines?:string[][]}) {
  if (raw) return (await readCrops(crops ?? [])).flat()
  await (ready ??= init('en'))
  let screen
  if (positioned) lines = tooltipColumns(positioned,pointer)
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
  const {presets, active} = createPresets(item, {
    league, currency:null, listingType:'online', collapseListings:'app',
    activateStockFilter:false, useEn:true, searchStatRange:10, defaultAllSelected:true
  })
  const {filters, stats} = presets.find(p=>p.id === active)!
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
  if(screen?.affixes && !stats.some(s=>!s.disabled) && !item.info.map && !item.info.unique)
    return {error:'No reliable modifiers. Try a larger tooltip.'}
  const build=(selected: StatFilter[])=>({
    body:createTradeRequest(filters,selected,item),
    mods:selected.map((s,i)=>({index:i,name:s.text,enabled:!s.disabled,editable:editable(s),
      affix:affix(s),min:s.roll?.min?.toString(),max:s.roll?.max?.toString()}))
  })
  const exact=build(stats)
  function comparable() {
    if(edits || enabled || item.isUnidentified || item.info.map) return
    const unique=item.rarity==='Unique'
    if(unique ? !exact.body.query.name : item.rarity!=='Rare' || !exact.body.query.filters?.type_filters?.filters?.category) return
    // Keep EE2's identity, variant options and exclusions. Relax numeric rolls only.
    const fixed=(s:StatFilter)=>s.disabled || !editable(s) || s.not || (s.option && s.tradeId[0]!=='item.elemental_dps')
    const rank=(s:StatFilter)=>{
      if(fixed(s) || !((s.roll?.min??0)>0)) return -1
      if(s.tradeId[0]==='item.total_dps') return 100
      if(['item.physical_dps','item.elemental_dps'].includes(s.tradeId[0])) return 98
      if(s.tradeId[0].startsWith('skill.')) return 96
      if(/level of .*skills/i.test(s.text)) return 99
      if(/movement speed/i.test(s.text)) return 90
      if(/^item\.(armour|energy_shield|evasion_rating)$/.test(s.tradeId[0])) return 85
      if(/total_life|total_elemental_resistance/.test(s.tradeId[0])) return 80
      if(/cast speed|spell damage|critical damage bonus/i.test(s.text)) return 70
      return s.tradeId[0].startsWith('item.') ? 10 : 30
    }
    const ranked=stats.filter(s=>rank(s)>=0).sort((a,b)=>rank(b)-rank(a))
    const keep=ranked.slice(0,2)
    if(!unique && !keep.length) return
    const selected=stats.map(s=>{
      if(fixed(s)) return s
      if(unique || !keep.includes(s)) return {...s,disabled:true}
      // Preserve discrete skill tiers and the EE2 DPS threshold.
      const min=s.roll!.min!
      const limit=rank(s)>=95 || min<10 ? min : Math.floor(min*9)/10
      return {...s,roll:{...s.roll!,min:limit}}
    })
    const result=build(selected)
    if(JSON.stringify(result.body)!==JSON.stringify(exact.body)) return result
  }
  const similar=comparable()
  return {...exact,screenText:screen?.text,apsCorrected:screen?.apsCorrected,
    unknown:item.unknownModifiers.length+(screen?.missed??0),similar}
}
