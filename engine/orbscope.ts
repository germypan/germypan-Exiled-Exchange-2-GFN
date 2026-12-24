// Adapt the pinned EE2 parser and filter builders, not the Electron UI.
import { fromScreen } from './screen'
import { readCrops, type Crop } from './ocr'
import { init } from '@/assets/data'
import { parseClipboard } from '@/parser'
import { createPresets } from '@/web/price-check/filters/create-presets'
import { createTradeRequest } from '@/web/price-check/trade/pathofexile-trade'

let ready: Promise<void>
export async function run({text, league, enabled, crops, lines}: {text:string, league:string, enabled?:number[], crops?:Crop[], lines?:string[][]}) {
  await (ready ??= init('en'))
  let screen
  if (lines || crops) {
    const candidates = (lines ?? await readCrops(crops!)).map(fromScreen).filter(x=>x!=null)
    if (new Set(candidates.map(x=>x.text)).size!==1) return {error:'No reliable tooltip. Hover over the item and press Ctrl+Alt+D again.'}
    screen=candidates[0]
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
  const body = createTradeRequest(filters,stats,item)
  if(screen?.affixes && !stats.some(s=>!s.disabled) && !item.info.map && !item.info.unique)
    return {error:'No reliable modifiers. Try a larger tooltip.'}
  return {body, screenText:screen?.text, unknown:item.unknownModifiers.length+(screen?.missed??0), mods:stats.map((s,i)=>({index:i,name:s.text,enabled:!s.disabled,min:s.roll?.min?.toString(),max:s.roll?.max?.toString()}))}
}
