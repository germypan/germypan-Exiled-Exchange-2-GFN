import { magicBasetype } from '@/parser/magic-name'
import { nameMatcher } from './name-match'
import { ITEMS_ITERATOR, STATS_ITERATOR } from '@/assets/data'
import { tryParseTranslation } from '@/parser/stat-translations'
import { ModifierType } from '@/parser/modifiers'
import { parseClipboard } from '@/parser'

// The game renders all caps and omits the clipboard's headers. Match against EE2's
// local vocabulary, retaining the numbers from the image, never guessing a roll.
const listingNote=(s:string)=>/^(?:[-–—~(]*\s*(?:b\s*[/|]\s*[o0]|price|note)\b|[-–—~]?\s*\d+(?:[.,]\d+)?\s+(?:chaos|exalted|divine|alch|regal)(?:\s+orbs?)?\b)/i.test(s)
// A trade listing can put the currency on its own line, next to a fee or seller.
const listingUI=(s:string)=>/^(?:asking price\s*:|fee\s*:|(?:.*\s)?listed\s+\d+\s+\w+\s+ago\b|(?:.*\s)?(?:travel to hideout|ignore player)\b|(?:poe\.ninja|unit estimate)\b)/i.test(s)
const pricedAmount=(s:string)=>/^(?:[~≈-]?\s*)?\d+(?:[.,]\d+)?\s*(?:[x×*]|[|:])?\s*(?:[a-z]+\s+){1,4}orbs?$/i.test(s)
const key=(s:string)=>s.toLowerCase().replace(/[^a-z0-9%]/g,'')
const norm=(s:string)=>s.toLowerCase().replace(/[+-]?\d+(?:\.\d+)?/g,'#').replace(/[^a-z%#]/g,'')
const clean=(s:string)=>s.trim().replace(/\s+/g,' ').replace(/([+\-])\s+(?=\d)/g,'$1').replace(/\s+%/g,'%').replace(/[.,;]+$/,'')
const props=['Item Level','Monster Level','Quality','Armour','Evasion Rating','Energy Shield','Physical Damage','Elemental Damage','Chaos Damage','Critical Hit Chance','Attacks per Second','Block Chance','Spirit','Level','Stack Size','Sockets','Requires']
const properties=new Map(props.map(p=>[key(p),p]))
const categories=new Map([['Focus','Foci'],['Ring','Rings'],['Amulet','Amulets'],['Body Armour','Body Armours'],['Map','Waystones'],['Waystone','Waystones'],['Boots','Boots'],['Gloves','Gloves'],['Jewel','Jewels'],['Helmet','Helmets'],['Belt','Belts'],['Currency','Currency'],['UncutSkillGem','Uncut Skill Gems']])
let items: Map<string,any[]>
let closest:ReturnType<typeof nameMatcher>
let modifiers: Map<string,Set<string>>
function index() {
  if(items) return
  items=new Map()
  for (const i of ITEMS_ITERATOR('"name":')) {
    // A missing icon does not invalidate a base type. Skip class headings such
    // as "Ring", which otherwise become a second item inside "Ruby Ring".
    if(!['ITEM','UNIQUE','GEM'].includes(i.namespace)||!i.name) continue
    if(i.namespace==='ITEM' && !i.tradeTag && key(i.name)===key(i.craftable?.category??'')) continue
    const id=key(i.name)
    if(!items.has(id)) items.set(id,[])
    // EE2 indexes some fragments once per item class, including quest aliases.
    const group=items.get(id)!
    if(i.tradeTag && i.namespace==='ITEM' && group.some(e=>e.namespace===i.namespace &&
      e.name===i.name && e.tradeTag===i.tradeTag && e.icon===i.icon)) continue
    group.push(i)
  }
  closest=nameMatcher(items)
  modifiers=new Map()
  for(const entry of STATS_ITERATOR('"matchers":')) {
    for(const stat of ('stats' in entry ? entry.stats : [entry])) {
      for(const match of stat.matchers) {
        if(match.advanced||match.string.includes('\n')) continue
        const id=norm(match.string)
        if (!modifiers.has(id)) modifiers.set(id,new Set())
        modifiers.get(id)!.add(match.string.trim())
      }
    }
  }
}
function names(line:string) {
  const cleaned=key(line)
  const exact=items.get(cleaned)
  if(exact) return exact
  // Small non-text flourishes either side of the name on the tooltip border.
  if(cleaned.length<8 || cleaned.length>60) return []
  const found = []
  for(let l=0;l<=2;l++) for(let r=0;r<=2;r++) {
    if(!l&&!r)continue
    const name=cleaned.slice(l,cleaned.length-r)
    const candidates=items.get(name)
    if(candidates && name.length>=7) found.push(...candidates)
  }
  return found.length===1 ? found : []
}
// Streams can join lines or render an uppercase I as a lowercase l. Only
// use the corrected spelling if it resolves to one unambiguous dictionary key.
const normalizedName=(s:string)=>key(s).replace(/[1l]/g,'i').replace(/0/g,'o')
let alternate:Map<string,Set<string>>
function dictionary(line:string) {
  const match=names(line)
  if(match.length || key(line).length<7 || /\d/.test(line)) return match
  if(!alternate) {
    alternate=new Map()
    for(const id of items.keys()) {
      if(/[0-9]/.test(id)) continue
      const spelling=normalizedName(id)
      if(!alternate.has(spelling)) alternate.set(spelling,new Set())
      alternate.get(spelling)!.add(id)
    }
  }
  const ids=alternate.get(normalizedName(line))
  return ids?.size===1 ? items.get([...ids][0])! : []
}
function canonical(line:string) {
  const match=dictionary(line)
  return match.length===1 ? match[0].name : match.length ? line : closest(line) ?? line
}
// A magic item has a single decorated base name, unlike a rare's two-line header.
function magicTitle(line:string) {
  const s=clean(line)
  if(!/^[a-z'’-]+(?: [a-z'’-]+){1,8}$/i.test(s) || dictionary(s).length || listingNote(s)) return
  const title=s.toLowerCase().replace(/\b[a-z]/g,c=>c.toUpperCase()).replace(/ (Of|The) /g,w=>w.toLowerCase())
  const base=magicBasetype(title)
  if(!base || base===title || !items.get(key(base))?.some(e=>e.craftable && !e.tradeTag && !e.map)) return
  const before=title.slice(0,title.indexOf(base)).trim()
  const after=title.slice(title.indexOf(base)+base.length).trim()
  if(before && (!/^[a-z'’-]+$/i.test(before) || /^(buy|sell|price|trade|your|the|to|for|looking|chat|item)$/i.test(before))) return
  if(after && !/^of /i.test(after)) return
  return {title,base}
}
function splitTitle(line:string) {
  const s=clean(line)
  if(listingNote(s) || pricedAmount(s) || dictionary(s).length || s.length>110) return [s]
  const currency=s.match(/^(.+?)\s+(Stack Size\s*:\s*\d+\s*\/\s*\d+)$/i)
  if(currency && dictionary(currency[1]).some(x=>x.craftable?.category==='Currency'||x.tradeTag))
    return [currency[1],currency[2]]
  if(!/^[a-z0 '’-]+$/i.test(s)) return [s]
  const full=canonical(s)
  if(full!==s) return [full]
  const parts=s.split(' ')
  for(let n=1;n<parts.length;n++) {
    const title=parts.slice(0,n).join(' '), base=parts.slice(n).join(' ')
    const corrected=canonical(base)
    const entry=items.get(key(corrected))
    if(entry?.length!==1 || entry[0].namespace!=='ITEM' || entry[0].tradeTag || !entry[0].craftable) continue
    const unique=items.get(key(canonical(title)))?.find(x=>x.namespace==='UNIQUE' && key(x.unique?.base||'')===key(corrected))
    if(unique) return [unique.name,corrected]
    if(n>=2 && n<=4 && !dictionary(title).length && !/^(?:the|buy|sell|price|trade|chat|looking|for|to|you|your)\b/i.test(title))
      return [title,corrected]
  }
  return [s]
}
function mod(line:string) {
  const candidates=modifiers.get(norm(line))
  if(!candidates || candidates.size!==1) return
  const values=line.match(/[+-]?\d+(?:\.\d+)?/g)??[]
  const pattern=[...candidates][0]
  if(pattern.split('#').length!==values.length+1) return
  let i=0
  const value=pattern.replace(/#/g,()=>values[i++])
  if(tryParseTranslation({string:value,unscalable:false},ModifierType.Explicit)) return value
}
export function fromScreen(input:string[]) {
  index()
  const magic=magicTitle(input[0]??'')
  if(magic) input=[magic.base,...input.slice(1)]
  const lines=input.slice(0,100).map(clean).filter(x=>x.length>0&&x.length<180)
    .flatMap((line,i)=>i<6 ? splitTitle(line) : [line])
  // Windows OCR may separate the coloured damage ranges into different lines.
  for(let n=0;n<lines.length;n++) {
    if(!/^Elemental Damage:/i.test(lines[n])) continue
    while(/^\s*,?\s*\d{1,5}\s*[-–—]\s*\d{1,5}$/.test(lines[n+1]??'')) {
      lines[n]=lines[n].replace(/,\s*$/,'')+', '+lines.splice(n+1,1)[0].replace(/^,\s*/,'')
    }
    lines[n]=lines[n].replace(/(\d)\s+(?=\d+\s*[-–—])/g,'$1, ')
  }
  // A name can be split vertically by OCR. Never join independent item names.
  for(let n=0;n<Math.min(lines.length-1,5);n++) {
    const combined=lines[n]+' '+lines[n+1]
    // EE2 can list several variants under one unique name. Require its exact
    // base before treating an independent dictionary word as part of the title.
    const joined=items.get(key(combined))?.filter(x=>x.namespace==='UNIQUE')
    if(joined?.some(x=>dictionary(lines[n+2]??'').some(b=>b.namespace==='ITEM' && key(b.name)===key(x.unique?.base||'')))) {
      lines.splice(n,2,combined)
      continue
    }
    if(dictionary(lines[n]).length || dictionary(lines[n+1]).length) continue
    if(dictionary(combined).length===1) lines.splice(n,2,combined)
  }
  const candidates=lines.slice(0,6).map((line,i)=>({i,entries:listingNote(line)?[]:dictionary(line)})).filter(x=>x.entries.length)
  if(!candidates.length) return
  let {i,entries}=candidates[0]
  const next=lines[i+1] && dictionary(lines[i+1]).find(x=>x.namespace==='ITEM')
  const unique=entries.find(x=>x.namespace==='UNIQUE' && next && key(next.name)===key(x.unique?.base||''))
  if(!unique && entries.some(x=>x.namespace==='UNIQUE')) return
  if(unique) {
    i++
    entries=[next]
  }
  if(entries.length!==1) return
  const base=entries[0]
  const category=base.craftable?.category||base.namespace
  const currency=category==='Currency'||!!base.tradeTag&&!base.map&&category!=='UncutSkillGem'
  if(currency && (lines.some(listingUI) || pricedAmount(lines[i]))) return
  const gem=base.namespace==='GEM'||category.startsWith('Uncut')
  let rarity=magic?'Magic':unique?'Unique':currency?'Currency':gem?'Gem':i===0?'Normal':'Rare'
  // The trade card's ornament can produce short stray characters after the
  // two uppercase name words. Never trim a normally capitalized name.
  const title=rarity==='Rare' ? lines[i-1].replace(/^([A-Z][A-Z'\-]{2,}(?: [A-Z][A-Z'\-]{2,}){1,3}) [a-z]{1,3}(?: [A-Z]{1,2})?$/,'$1') : ''
  const label=unique?.name || (rarity==='Rare' ? title.replace(/[^a-zA-Z '-]/g,'').trim():'')
  if(rarity==='Rare' && (!label||label.length>65||label===base.name)) return
  if(!unique && candidates.some(x=>x.i>i && x.entries[0].namespace==='ITEM' && x.entries[0].name!==base.name)) return
  const raw:string[]=[]
  const requirements:string[]=[]
  const itemLevel:string[]=[]
  const sockets:string[]=[]
  let apsCorrected=false
  const affixes:string[]=[]
  const flags:string[]=[]
  let missed=0
  for(const line of lines.slice(i+1)) {
    if(/^corrupted$/i.test(line)) {flags.push('Corrupted'); continue}
    if(/^unidentified$/i.test(line)) {flags.push('Unidentified'); continue}
    if(listingNote(line) || /^~|^\(?[a-z]\/o\b/i.test(line)) break
    const pair = line.match(/^([^:]{1,42}):\s*(.+)$/)
    if(pair && properties.has(key(pair[1].split('(')[0]))) {
      const field=properties.get(key(pair[1].split('(')[0]))
      let value=pair[2].replace(/\b(level|strength|dexterity|intelligence|str|dex|int)\b/gi,w=>w[0].toUpperCase()+w.slice(1).toLowerCase())
      if(field==='Requires' && !/^(?:Level\s+\d+)?(?:[ ,]*\d+\s*(?:Str|Strength))?(?:[ ,]*\d+\s*(?:Dex|Dexterity))?(?:[ ,]*\d+\s*(?:Int|Intelligence))?$/i.test(value)) {
        // A malformed requirement is not a trade filter; don't invalidate the weapon.
        missed++
        continue
      }
      if(field==='Attacks per Second') {
        // A dropped separator is common on small tooltips: 1.45 becomes 145.
        // Never reinterpret a valid decimal, nor invent a rate for ambiguous OCR.
        const match=value.match(/^([1-5])(?:\s*[,.:]\s*|\s+)?(\d{2})(?:\s*\(augmented\))?$/i)
        if(match && !value.includes('.')) {
          apsCorrected=true
          value=match[1]+'.'+match[2]
        } else {
          value=value.replace(/\s*([.,])\s*/g,'.').replace(/\s*\(augmented\)$/i,'')
          if(!/^\d(?:\.\d{1,2})?$/.test(value) || +value<0.1 || +value>8) {
            missed++
            continue
          }
        }
      }
      if(field==='Physical Damage'||field==='Elemental Damage') {
        value=value.replace(/\s*[-–—]\s*/g,'-').replace(/,\s*/g,', ').replace(/\s*\(augmented\)$/i,'')
        if(!/^\d{1,5}-\d{1,5}(?:, \d{1,5}-\d{1,5}){0,2}$/.test(value) ||
            value.split(', ').some(range=>{const [lo,hi]=range.split('-').map(Number);return hi<lo})) {
          missed++
          continue
        }
      }
      // EE2 parses each section once. Item Level, Requirements and Sockets must
      // not consume the section containing the damage, critical chance and APS.
      const section=field==='Item Level'?itemLevel:field==='Requires'?requirements:field==='Sockets'?sockets:raw
      section.push(field+': '+value)
      continue
    }
    const text=line.replace(/^ADOS (\d+) TO /i,'Adds $1 to ')
      .replace(/\b(?:lffe|l1fe|iife)\b/gi,'Life').replace(/\bres[l1]stance\b/gi,'Resistance')
    const stat=mod(text)
    if(!stat) {
      // Split a pair of joined modifiers only when both full translations match.
      const pieces=text.split(/\s+(?=[+-]?\d+(?:\.\d+)?%?\s+)/)
      if(pieces.length===2) {
        const first=mod(pieces[0]), second=mod(pieces[1])
        if(first && second) { affixes.push(first,second); continue }
      }
    }
    if(stat) affixes.push(stat)
    else if (!currency&&!gem && /\d/.test(line) && /[a-z]{3}/i.test(line) && !/^requires|^level|^quality/i.test(line)) missed++
  }
  if(!currency&&!gem&&!unique && !base.map && !affixes.length && !flags.includes('Unidentified')) return
  // A fuzzy currency/gem must have independent evidence from the tooltip.
  if((currency||gem) && !raw.length && !affixes.length && !input.some(l=>dictionary(clean(l)).length))
    return
  if(rarity==='Normal' && affixes.length && !base.map) return
  if(rarity==='Normal' && base.map) rarity='Rare'
  const name=magic?.title ?? [label,base.name].filter(Boolean).join('\n')
  const itemClass=categories.get(category) ?? (gem?'Gems':category+'s')
  // An untrusted or missing rate cannot support a DPS filter. Keep the
  // explicit mods rather than multiplying by zero or a guessed attack speed.
  if(!raw.some(l=>l.startsWith('Attacks per Second: '))) {
    for(let n=raw.length-1;n>=0;n--) if(/^(Physical|Elemental) Damage:/.test(raw[n])) raw.splice(n,1)
  }
  const parts=[['Item Class: '+itemClass,'Rarity: '+rarity,name],raw,requirements,sockets,itemLevel,affixes,flags].filter(x=>x.length)
  if(parts.length<2 && currency) parts.push(['Stack Size: 1/1'])
  if(parts.length<2) return
  const text=parts.map(x=>x.join('\n')).join('\n--------\n')+'\n'
  // A single malformed OCR candidate must never abort the other tooltip columns.
  let parsed
  try { parsed=parseClipboard(text) } catch { return }
  if(!parsed.isOk()) return
  const item=parsed._unsafeUnwrap()
  if(affixes.length && !item.statsByType.length) return
  const stack=lines.slice(i+1).map(l=>l.match(/^Stack Size\s*:\s*(\d+)\s*\/\s*(\d+)$/i)).filter(Boolean)
  const count=stack.length===1 && +stack[0]![1]>0 && +stack[0]![1]<=+stack[0]![2] && +stack[0]![2]<=99999 ? +stack[0]![1] : null
  return {text,rarity,missed,affixes:affixes.length,apsCorrected,name:base.name,count}
}

// Port of MaxOverlay-POE2 v1.2.1, maxoverlay.py resolve_fullscreen.
// Copyright (c) 2026 MaxDistroyer. MIT; see upstream/MAXOVERLAY-LICENSE.
// Use the local EE2 dictionary with bounded fuzzy matching and require a
// valid item before a query can leave the app.
export type PositionedLine = {text:string,x:number,y:number,w:number,h:number}
export type Pointer = {x:number,y:number}
export function tooltipColumns(input:PositionedLine[], pointer?:Pointer):string[][] {
  index()
  const rows=input.slice(0,2000).filter(l=>l.h>0 && l.w>0 && l.text.length<180)
    .map(l=>({...l,cx:l.x+l.w/2,cy:l.y+l.h/2,text:clean(l.text)})).sort((a,b)=>a.y-b.y)
  // Pair adjacent lines in the same column, not neighboring search results.
  for(let i=0;i<rows.length;i++) {
    const a=rows[i]
    if(dictionary(a.text).length || a.text.length>50 || /[0-9%:]/.test(a.text)) continue
    for(let j=i+1;j<Math.min(i+12,rows.length);j++) {
      const b=rows[j]
      if(b.y>a.y+2.8*a.h) break
      if(b.y<a.y+a.h*.7 || Math.abs(a.cx-b.cx)>Math.max(20,Math.max(a.w,b.w)*.5)) continue
      if(dictionary(b.text).length || /[0-9%:]/.test(b.text)) continue
      const combined=a.text+' '+b.text
      if(dictionary(combined).length!==1) continue
      a.text=combined
      a.h=b.y+b.h-a.y
      a.w=Math.max(a.w,b.w)
      rows.splice(j,1)
      break
    }
  }
  const anchors=rows.filter(l=>!listingNote(l.text) && !pricedAmount(l.text) && (splitTitle(l.text).some(s=>dictionary(s).length) || magicTitle(l.text)))
  const priceHints=rows.filter(l=>listingUI(l.text))
  const hasEquipment=anchors.some(l=>splitTitle(l.text).some(s=>dictionary(s).some(e=>
    e.namespace==='UNIQUE' || (e.namespace==='ITEM' && !e.tradeTag && e.craftable?.category!=='Currency'))))
  if(anchors.length>32) return []
  const result:string[][]=[]
  const pointed:string[][]=[]
  const visited = new Set<typeof rows[number]>()
  for(const name of anchors) {
    if (visited.has(name)) continue
    const isCoin=dictionary(name.text).some(e=>e.craftable?.category==='Currency'||e.tradeTag)
    if(isCoin && priceHints.some(l=>Math.abs(l.cy-name.cy)<170 && Math.abs(l.cx-name.cx)<Math.max(180,l.w/2+45))) continue
    const near=rows.filter(l=>l.y>=name.y-name.h && l.y<=name.y+820 && Math.abs(l.cx-name.cx)<360)
    const previous=rows.filter(l=>l.y<name.y && Math.abs(l.cx-name.cx)<Math.max(28,name.w/2)
      && Math.abs(l.y+l.h-name.y)<l.h*1.8 && l.text.length<65 && !/[0-9%:]/.test(l.text)).pop()
    if(previous && !dictionary(previous.text).length && !near.includes(previous)) near.unshift(previous)
    const tip:string[]=[]
    let bottom:number|undefined
    let left=name.x, right=name.x+name.w, top=name.y
    for(const l of near) {
      if (isCoin && l.y<name.y && dictionary(l.text).length) continue
      if (bottom!=null && l.y-bottom>Math.max(130,name.h*6)) break
      if (l!==name && l!==previous && Math.abs(l.cx-name.cx)>Math.max(74,l.w/2+24,name.w/2)) continue
      if (l!==name && l!==previous && l.y>name.y && dictionary(l.text).length &&
        !(dictionary(name.text).some(x=>x.namespace==='UNIQUE') && l.y<=name.y+name.h*2.8)) break
      tip.push(l.text)
      left=Math.min(left,l.x)
      right=Math.max(right,l.x+l.w)
      top=Math.min(top,l.y)
      visited.add(l)
      bottom=Math.max(l.y+l.h,bottom??0)
      if(tip.length===100) break
    }
    if (tip.length>0) {
      // A naked currency label alongside a weapon is not proof of a currency tooltip.
      if(isCoin && hasEquipment && !tip.some(l=>/^stack size\s*:\s*\d+/i.test(l))) continue
      result.push(tip)
      if(pointer && pointer.x>=left-12 && pointer.x<=right+12 && pointer.y>=top-12 && pointer.y<=bottom!+12)
        pointed.push(tip)
    }
  }
  // Never substitute a different column if the pointed tooltip is incomplete.
  return pointed.length ? pointed : result
}
