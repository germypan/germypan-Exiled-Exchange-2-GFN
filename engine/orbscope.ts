// Adapt the pinned EE2 parser and filter builders, not the Electron UI.
import { init } from '@/assets/data'
import { parseClipboard } from '@/parser'
import { createPresets } from '@/web/price-check/filters/create-presets'
import { createTradeRequest } from '@/web/price-check/trade/pathofexile-trade'

let ready: Promise<void>
export async function run({text, league, enabled}: {text:string, league:string, enabled?:number[]}) {
  await (ready ??= init('en'))
  if (!text.startsWith("Item Class: ") || !text.includes("\nRarity: ")) return {error:"Testo dell’oggetto incompleto."}
  const parsed = parseClipboard(text)
  if (!parsed.isOk()) return {error:'Oggetto non riconosciuto. Copia il testo completo in inglese.'}
  const item = parsed._unsafeUnwrap()
  const {presets, active} = createPresets(item, {
    league, currency:null, listingType:'online', collapseListings:'app',
    activateStockFilter:false, useEn:true, searchStatRange:10, defaultAllSelected:true
  })
  const {filters, stats} = presets.find(p=>p.id === active)!
  if (enabled) stats.forEach((s,i)=>s.disabled = !enabled.includes(i))
  const body = createTradeRequest(filters,stats,item)
  return {body, unknown:item.unknownModifiers.length, mods:stats.map((s,i)=>({index:i,name:s.text,enabled:!s.disabled,min:s.roll?.min?.toString(),max:s.roll?.max?.toString()}))}
}
