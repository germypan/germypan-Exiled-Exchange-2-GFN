import { ITEMS_ITERATOR, STATS_ITERATOR } from '@/assets/data'
import { tryParseTranslation } from '@/parser/stat-translations'
import { ModifierType } from '@/parser/modifiers'
import { parseClipboard } from '@/parser'

// The game renders all caps and omits the clipboard's headers. Match against EE2's
// local vocabulary, retaining the numbers from the image, never guessing a roll.
const key=(s:string)=>s.toLowerCase().replace(/[^a-z0-9%]/g,'')
const norm=(s:string)=>s.toLowerCase().replace(/[+-]?\d+(?:\.\d+)?/g,'#').replace(/[^a-z%#]/g,'')
const clean=(s:string)=>s.trim().replace(/\s+/g,' ').replace(/([+\-])\s+(?=\d)/g,'$1').replace(/\s+%/g,'%').replace(/[.,;]+$/,'')
const props=['Item Level','Monster Level','Quality','Armour','Evasion Rating','Energy Shield','Physical Damage','Elemental Damage','Chaos Damage','Critical Hit Chance','Attacks per Second','Block Chance','Spirit','Level','Stack Size','Sockets','Requires']
const properties=new Map(props.map(p=>[key(p),p]))
const categories=new Map([['Focus','Foci'],['Ring','Rings'],['Amulet','Amulets'],['Body Armour','Body Armours'],['Map','Waystones'],['Waystone','Waystones'],['Boots','Boots'],['Gloves','Gloves'],['Jewel','Jewels'],['Helmet','Helmets'],['Belt','Belts'],['Currency','Currency'],['UncutSkillGem','Uncut Skill Gems']])
let items: Map<string,any[]>
let modifiers: Map<string,Set<string>>
function index() {
  if(items) return
  items=new Map()
  for (const i of ITEMS_ITERATOR('"name":')) {
    if(!['ITEM','UNIQUE','GEM'].includes(i.namespace)||i.icon==='%NOT_FOUND%') continue
    const id=key(i.name)
    if(!items.has(id)) items.set(id,[])
    items.get(id)!.push(i)
  }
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
function splitTitle(line:string) {
  const s=clean(line)
  if(dictionary(s).length || s.length>110) return [s]
  const currency=s.match(/^(.+?)\s+(Stack Size\s*:\s*\d+\s*\/\s*\d+)$/i)
  if(currency && dictionary(currency[1]).some(x=>x.craftable?.category==='Currency'||x.tradeTag))
    return [currency[1],currency[2]]
  if(!/^[a-z '’-]+$/i.test(s)) return [s]
  const parts=s.split(' ')
  for(let n=1;n<parts.length;n++) {
    const title=parts.slice(0,n).join(' '), base=parts.slice(n).join(' ')
    const entry=items.get(key(base))
    if(entry?.length!==1 || entry[0].namespace!=='ITEM' || entry[0].tradeTag || !entry[0].craftable) continue
    const unique=items.get(key(title))?.find(x=>x.namespace==='UNIQUE')
    if(unique && key(unique.unique?.base||'')===key(base)) return [title,base]
    if(n>=2 && n<=4 && !dictionary(title).length && !/^(?:the|buy|sell|price|trade|chat|looking|for|to|you|your)\b/i.test(title))
      return [title,base]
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
  const lines=input.slice(0,100).map(clean).filter(x=>x.length>0&&x.length<180)
    .flatMap((line,i)=>i<6 ? splitTitle(line) : [line])
  const candidates=lines.slice(0,6).map((line,i)=>({i,entries:dictionary(line)})).filter(x=>x.entries.length)
  if(!candidates.length) return
  let {i,entries}=candidates[0]
  const unique=entries.find(x=>x.namespace==='UNIQUE')
  if(unique) {
    const next=lines[i+1] && dictionary(lines[i+1]).find(x=>x.namespace==='ITEM')
    if(!next||key(next.name)!==key(unique.unique?.base||'')) return
    i++
    entries=[next]
  }
  if(entries.length!==1) return
  const base=entries[0]
  const category=base.craftable?.category||base.namespace
  const currency=category==='Currency'||!!base.tradeTag&&!base.map&&category!=='UncutSkillGem'
  const gem=base.namespace==='GEM'||category.startsWith('Uncut')
  let rarity=unique?'Unique':currency?'Currency':gem?'Gem':i===0?'Normal':'Rare'
  const label=unique?.name || (rarity==='Rare' ? lines[i-1].replace(/[^a-zA-Z '-]/g,'').trim():'')
  if(rarity==='Rare' && (!label||label.length>65||label===base.name)) return
  if(!unique && candidates.some(x=>x.i>i&&x.i<3 && x.entries[0].namespace==='ITEM' && x.entries[0].name!==base.name)) return
  const raw:string[]=[]
  const affixes:string[]=[]
  const flags:string[]=[]
  let missed=0
  for(const line of lines.slice(i+1)) {
    if(/^corrupted$/i.test(line)) {flags.push('Corrupted'); continue}
    if(/^unidentified$/i.test(line)) {flags.push('Unidentified'); continue}
    if(/^~|^\(?[a-z]\/o\b|^price:|^note:/i.test(line)) break
    const pair = line.match(/^([^:]{1,42}):\s*(.+)$/)
    if(pair && properties.has(key(pair[1].split('(')[0]))) {
      const field=properties.get(key(pair[1].split('(')[0]))
      const value=pair[2].replace(/\b(level|strength|dexterity|intelligence)\b/gi,w=>w[0].toUpperCase()+w.slice(1).toLowerCase())
      raw.push(field+': '+value)
      continue
    }
    const text=line.replace(/^ADOS (\d+) TO /i,'Adds $1 to ')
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
  if(rarity==='Normal' && affixes.length && !base.map) return
  if(rarity==='Normal' && base.map) rarity='Rare'
  const name=[label,base.name].filter(Boolean).join('\n')
  const itemClass=categories.get(category) ?? (gem?'Gems':category+'s')
  const parts=[['Item Class: '+itemClass,'Rarity: '+rarity,name],raw,affixes,flags].filter(x=>x.length)
  if(parts.length<2 && currency) parts.push(['Stack Size: 1/1'])
  if(parts.length<2) return
  const text=parts.map(x=>x.join('\n')).join('\n--------\n')+'\n'
  const parsed=parseClipboard(text)
  if(!parsed.isOk()) return
  const item=parsed._unsafeUnwrap()
  if(affixes.length && !item.statsByType.length) return
  return {text,missed,affixes:affixes.length}
}

// Port of MaxOverlay-POE2 v1.2.1, maxoverlay.py resolve_fullscreen.
// Copyright (c) 2026 MaxDistroyer. MIT; see upstream/MAXOVERLAY-LICENSE.
// Replace loose fuzzy matching with the local EE2 dictionary and require a
// valid item before a query can leave the app.
export type PositionedLine = {text:string,x:number,y:number,w:number,h:number}
export function tooltipColumns(input:PositionedLine[]):string[][] {
  index()
  const rows=input.slice(0,2000).filter(l=>l.h>0 && l.w>0 && l.text.length<180)
    .map(l=>({...l,cx:l.x+l.w/2,text:clean(l.text)})).sort((a,b)=>a.y-b.y)
  const anchors=rows.filter(l=>splitTitle(l.text).some(s=>dictionary(s).length))
  if(anchors.length>32) return []
  const result:string[][]=[]
  const visited = new Set<typeof rows[number]>()
  for(const name of anchors) {
    if (visited.has(name)) continue
    const near=rows.filter(l=>l.y>=name.y-name.h && l.y<=name.y+820 && Math.abs(l.cx-name.cx)<360)
    const previous=rows.filter(l=>l.y<name.y && Math.abs(l.cx-name.cx)<Math.max(28,name.w/2)
      && Math.abs(l.y+l.h-name.y)<l.h*1.8 && l.text.length<65 && !/[0-9%:]/.test(l.text)).pop()
    if(previous && !near.includes(previous)) near.unshift(previous)
    const tip:string[]=[]
    let bottom:number|undefined
    for(const l of near) {
      if (bottom!=null && l.y-bottom>Math.max(130,name.h*6)) break
      if (l!==name && l!==previous && Math.abs(l.cx-name.cx)>Math.max(74,l.w/2+24,name.w/2)) continue
      if (l!==name && l!==previous && dictionary(l.text).length && l.y>name.y+name.h*2.8) break
      tip.push(l.text)
      visited.add(l)
      bottom=Math.max(l.y+l.h,bottom??0)
      if(tip.length===100) break
    }
    if (tip.length>0) result.push(tip)
  }
  return result
}
