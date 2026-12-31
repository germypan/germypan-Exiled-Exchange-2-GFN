import { magicBasetype } from '@/parser/magic-name'
import { nameMatcher, distance } from './name-match'
import { CLIENT_STRINGS, ITEMS_ITERATOR, STATS_ITERATOR } from '@/assets/data'
import { tryParseTranslation } from '@/parser/stat-translations'
import { ModifierType } from '@/parser/modifiers'
import { parseClipboard } from '@/parser'
import catalog from './trade-catalog.json'
// Optional validated additions supplied by the local host before module load.
// Keep supplemental names out of the approximate matcher.
const extra=(globalThis as any).orbCatalog as typeof catalog|undefined
if(extra) {
  catalog.items.push(...extra.items)
  catalog.commodities.push(...extra.commodities,...extra.fragments)
  catalog.runes.push(...extra.runes)
}

// The game renders all caps and omits the clipboard's headers. Match against EE2's
// local vocabulary, retaining the numbers from the image, never guessing a roll.
const listingNote=(s:string)=>/^(?:[-–—~(]*\s*(?:b\s*[/|]\s*[o0]|price|note)\b|[-–—~]?\s*\d+(?:[.,]\d+)?\s+(?:chaos|exalted|divine|alch|regal)(?:\s+orbs?)?\b)/i.test(s)
// A trade listing can put the currency on its own line, next to a fee or seller.
const listingUI=(s:string)=>/^(?:asking price\s*:|fee\s*:|(?:.*\s)?listed\s+\d+\s+\w+\s+ago\b|(?:.*\s)?(?:travel to hideout|ignore player)\b|(?:poe\.ninja|unit estimate)\b)/i.test(s)
const pricedAmount=(s:string)=>/^(?:[~≈-]?\s*)?\d+(?:[.,]\d+)?\s*(?:[x×*]|[|:])?\s*(?:[a-z]+\s+){1,4}orbs?$/i.test(s)
const key=(s:string)=>s.toLowerCase().replace(/[^a-z0-9%]/g,'')
const norm=(s:string)=>s.toLowerCase().replace(/[+-]?\d+(?:\.\d+)?/g,'#').replace(/[^a-z%#]/g,'')
// Alt exposes the roll interval after each value, including decimal and
// two-endpoint mods. Remove only numeric intervals, before token counting.
const clean=(s:string)=>s.trim()
  .replace(/^\W*(?:ele|le|e)?mental damage\s*[:;]/i,'Elemental Damage:')
  .replace(/^(Elemental Damage:.*\d)[/;]$/i,'$1')
  .replace(/^\W*[a-z]?ritical hit chance\s*[:;]/i,'Critical Hit Chance:')
  .replace(/^\W*(?:re|e)?quires\s*[:;]/i,'Requires:')
  .replace(/^(quality|physical damage|armour|energy shield|evasion rating|attacks per second|item level|sockets)\s*[;：]/i,'$1:')
  .replace(/^quality\s*:?\s*\+?\s*(\d{1,2})\s*(?:%|0\/[0o]|96)$/i,'Quality: +$1%')
  .replace(/^\W*(?:dd|d)?s (?=\d+ to \d+ (?:fire|cold|lightning|physical|chaos) dama)/i,'Adds ')
  .replace(/^(?:in|n|ain) (?=\d+ (?:mana|life) per enemy killed)/i,'Gain ')
  .replace(/^(?:eq|q)?uires:\s*(?=level\s+\d)/i,'Requires: ')
  .replace(/^X?DDS (?=\d+ TO )/i,'Adds ')
  .replace(/\bdamace\b/gi,'Damage')
  .replace(/^critical hit chance:\s*([\d.]+%)\)$/i,'Critical Hit Chance: $1')
  .replace(/(\d)\s*\(\s*[+-]?\d+(?:[.,]\d+)?\s*[%]?\s*[-–—]\s*[+-]?\d+(?:[.,]\d+)?%?\s*\)/g,'$1')
  .replace(/^.*\bITEM LEVEL\s*:?\s*(\d{1,3})$/i,'Item Level: $1')
  .replace(/\s+/g,' ').replace(/([+\-])\s+(?=\d)/g,'$1').replace(/\s+%/g,'%').replace(/[.,;]+$/,'')
const props=['Item Level','Monster Level','Quality','Armour','Evasion Rating','Energy Shield','Physical Damage','Elemental Damage','Chaos Damage','Critical Hit Chance','Attacks per Second','Block Chance','Spirit','Level','Stack Size','Sockets','Requires']
const properties=new Map(props.map(p=>[key(p),p]))
const categories=new Map([['Focus','Foci'],['Ring','Rings'],['Amulet','Amulets'],['Body Armour','Body Armours'],['Map','Waystones'],['Waystone','Waystones'],['Boots','Boots'],['Gloves','Gloves'],['Jewel','Jewels'],['Helmet','Helmets'],['Belt','Belts'],['Currency','Currency'],['UncutSkillGem','Uncut Skill Gems']])
const baseIndex=new Map<string,any>()
const uniqueByBase=new Map<string,any[]>()
let items: Map<string,any[]>
let closest:ReturnType<typeof nameMatcher>
let modifiers: Map<string,Set<string>>
function index() {
  if(items) return
  // Use the same localized labels and capitalization as EE2.
  for(const [id,label] of Object.entries(CLIENT_STRINGS)) {
    if(typeof label!=='string' || !label.endsWith(': ')) continue
    const name=label.slice(0,-2)
    if(properties.has(key(name)) || id.startsWith('WAYSTONE_') ||
       ['RUNIC_WARD','RELOAD_SPEED','MAP_TIER','TALISMAN_TIER'].includes(id))
      properties.set(key(name),name)
  }
  items=new Map()
  for (const i of ITEMS_ITERATOR('"name":')) {
    // A missing icon does not invalidate a base type. Skip class headings such
    // as "Ring", which otherwise become a second item inside "Ruby Ring".
    if(!['ITEM','UNIQUE','GEM'].includes(i.namespace)||!i.name) continue
    if(i.namespace==='ITEM' && !i.tradeTag) baseIndex.set(key(i.name),i)
    if(i.namespace==='UNIQUE' && i.unique?.base) {
      const id=key(i.unique.base)
      if(!uniqueByBase.has(id)) uniqueByBase.set(id,[])
      uniqueByBase.get(id)!.push(i)
    }
    if(i.namespace==='ITEM' && !i.tradeTag && key(i.name)===key(i.craftable?.category??'')) continue
    const id=key(i.name)
    if(!items.has(id)) items.set(id,[])
    // EE2 indexes some fragments once per item class, including quest aliases.
    const group=items.get(id)!
    if(i.tradeTag && i.namespace==='ITEM' && group.some(e=>e.namespace===i.namespace &&
      e.name===i.name && e.tradeTag===i.tradeTag && e.icon===i.icon)) continue
    group.push(i)
  }
  for(const name of catalog.fragments)
    items.set(key(name),[{name,namespace:'ITEM',craftable:{category:'Currency'}}])
  closest=nameMatcher(items)
  for(const name of catalog.commodities)
    items.set(key(name),[{name,namespace:'ITEM',craftable:{category:'Currency'}}])
  // Extra catalog matches must be exact. Keep them out of fuzzy matching.
  for(const row of catalog.items) {
    if(row.disc || row.name || !['currency','gem'].includes(row.category)) continue
    const id=key(row.type)
    if(!items.has(id)) items.set(id,[{name:row.type,namespace:row.category==='gem'?'GEM':'ITEM',
      craftable:{category:row.category==='gem'?'Gem':'Currency'}}])
  }
  modifiers=new Map()
  for(const entry of STATS_ITERATOR('"matchers":')) {
    for(const stat of ('stats' in entry ? entry.stats : [entry])) {
      for(const match of stat.matchers) {
        if(match.advanced && !match.string.includes('\n')) continue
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
// Corrections must preserve the numeric slots, signs, percentages and word
// context. Discard ties rather than guessing between different trade stats.
const spellings=new Map<string,string[]>()
function closestModifier(id:string) {
  if(id.length<10 || id.length>120 || !id.includes('#')) return
  const shape=(s:string)=>s.replace(/[a-z]/g,'')
  if(!spellings.size) for(const key of modifiers.keys()) {
    const group=shape(key)
    if(!spellings.has(group)) spellings.set(group,[])
    spellings.get(group)!.push(key)
  }
  const limit=id.length>=20?2:1
  let best='', score=limit+1
  for(const candidate of spellings.get(shape(id))??[]) {
    if(Math.abs(candidate.length-id.length)>limit || candidate[0]!==id[0] ||
       candidate.split('#').some((part,i)=>!part!==!id.split('#')[i])) continue
    const d=distance(id,candidate)
    if(d>limit) continue
    if(d<score) {best=candidate; score=d}
    else if(d===score) best=''
  }
  return best ? modifiers.get(best) : undefined
}
function mod(line:string, fuzzy=false,type=ModifierType.Explicit) {
  if(/^\s*[.,]\d/.test(line)) return
  const id=norm(line)
  const candidates=modifiers.get(id) ?? (fuzzy ? closestModifier(id) : undefined)
  if(!candidates) return
  const values=line.match(/[+-]?\d+(?:\.\d+)?/g)??[]
  const resolved=new Set<string>()
  for(const pattern of candidates) {
    // EE2 translations can contain constants alongside editable rolls.
    // Never replace a literal number or infer a missing digit.
    let i=0, valid=true
    const value=pattern.replace(/#|[+-]?\d+(?:\.\d+)?/g,slot=>{
      const observed=values[i++]
      if(slot!=='#' && slot!==observed) valid=false
      return observed??''
    })
    if(!valid || i!==values.length) continue
    if(pattern.includes('\n') && norm(pattern)!==id) continue
    const parsed=tryParseTranslation({string:value,unscalable:false},type)
    if(parsed && (type===ModifierType.Explicit || parsed.stat.trade.ids?.[type]?.length))
      resolved.add(value)
  }
  if(resolved.size===1) return [...resolved][0]
}
// A tooltip edge can hide the end of a long line. Only complete a unique
// dictionary prefix when all numeric positions are already visible.
function clippedStat(text:string) {
  if(/^\s*[.,]\d/.test(text)) return
  const part=norm(text.replace(/^[^0-9a-z]*n (?=\d+ (?:life|mana) flask charges)/i,'Gain '))
  if(part.length<24 || !part.includes('#')) return
  const hits:string[]=[]
  for(const [id,patterns] of modifiers) {
    // The left edge can be hidden behind another window. Require a unique
    // suffix with every numeric slot intact and a short missing prefix.
    if(id.length>part.length && id.length<=part.length+14 && patterns.size===1 &&
       id.endsWith(part) && !/[#%]/.test(id.slice(0,-part.length))) {
      const rolls=text.match(/[+-]?\d+(?:\.\d+)?/g)??[]
      const complete=mod([...patterns][0].replace(/#/g,()=>rolls.shift()!))
      if(complete) hits.push(complete)
      continue
    }
    if(id.length<=part.length || id.length>part.length+16 || patterns.size!==1 ||
       id.replace(/[a-z]/g,'')!==part.replace(/[a-z]/g,'') || !id.startsWith(part.slice(0,10))) continue
    if(distance(part,id.slice(0,part.length))>1) continue
    const values=text.match(/[+-]?\d+(?:\.\d+)?/g)??[]
    const value=mod([...patterns][0].replace(/#/g,()=>values.shift()!))
    if(value) hits.push(value)
  }
  if(hits.length===1) return hits[0]
}
// A damaged leading roll is never usable as a price filter. Retain the
// matching modifier label for display if the remaining words identify it.
function partialLabel(text:string) {
  const words=text.match(/[a-z]{3,}(?:\s+[a-z]+){4,}/i)?.[0]
  if(!words) return
  const prefix=norm(words)
  if(prefix.length<22) return
  const labels=new Set<string>()
  for(const [id,patterns] of modifiers) {
    if(!/^#%?/.test(id) || !id.replace(/^#%?/,'').startsWith(prefix)) continue
    for(const pattern of patterns) labels.add(pattern)
  }
  if(labels.size===1) return [...labels][0]
}
// Keep Alt roll metadata separate from the reconstructed clipboard and query.
function tierHeader(line:string) {
  return line.match(/^\s*[{[(]?\s*(?:[PST]|tier\s*:?)\s*([1-9]\d?)\s*[\])}]?\s*$/i)
    ?? line.match(/^\s*\{?\s*(?:prefix|suffix|explicit|fractured|desecrated)\b.*?\btier\s*:?\s*([1-9]\d?)\b/i)
}
function splitTier(line:string) {
  const left=line.match(/^\s*[\[(]?(?:[PST]|tier\s*:?)\s*([1-9]\d?)[\])]?\s+(.+)$/i)
  const right=line.match(/^(.+?)\s+[\[(]?(?:[PST]|tier\s*:?)\s*([1-9]\d?)[\])]?\s*$/i)
  const stat=left?.[2]??right?.[1]
  return stat && mod(clean(stat),true) ? ['T'+(left?.[1]??right?.[2]),stat] : [line]
}
function observedTiers(input:string[]) {
  const tiers:{name:string,value:number,tier:number}[]=[]
  for(let i=1;i<input.length;i++) {
    const header=tierHeader(input[i-1])
    if(!header) continue
    const stat=mod(clean(input[i]),true)
    const nums=stat?.match(/[+-]?\d+(?:\.\d+)?/g)
    if(stat && nums?.length) tiers.push({name:norm(stat),value:nums.reduce((a,b)=>a+Number(b),0)/nums.length,tier:Number(header[1])})
  }
  return tiers
}
function observedRolls(input:string[]) {
  const ranges:{name:string,value:number,min:number,max:number,tier?:number}[]=[]
  for(const line of input) {
    const matches=[...line.matchAll(/([+-]?\d+(?:\.\d+)?)\s*\(\s*([+-]?\d+(?:[.,]\d+)?)%?\s*[-–—]\s*([+-]?\d+(?:[.,]\d+)?)%?\s*\)/g)]
    if(!matches.length) continue
    const stat=mod(clean(line).replace(/\s*\((?:rune|augment|implicit|enchant)\)$/i,''),true)
    if(!stat || (stat.match(/\d+(?:\.\d+)?/g)??[]).length!==matches.length) continue
    const mean=(i:number)=>matches.reduce((v,m)=>v+Number(m[i].replace(',','.')),0)/matches.length
    const value=mean(1), min=mean(2), max=mean(3)
    if(min<max && min<=value && value<=max)
      ranges.push({name:norm(stat),value,min,max})
  }
  return ranges
}
export function fromScreen(input:string[]) {
  index()
  input=input.flatMap(splitTier)
  const magic=magicTitle(input[0]??'')
  if(magic) input=[magic.base,...input.slice(1)]
  const lines=input.filter(l=>!tierHeader(l)).map(clean).filter(x=>x.length>0&&x.length<180)
    .flatMap((line,i)=>i<6 ? splitTitle(line) : [line])
  // Windows OCR may separate the coloured damage ranges into different lines.
  for(let n=0;n<lines.length;n++) {
    if(/^Quality:$/i.test(lines[n]) && /^\+?\d{1,2}(?:%|96|0\/[o0])$/i.test(lines[n+1]??'')) lines[n]=clean(lines[n]+' '+lines.splice(n+1,1)[0])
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
  // Match a damaged title only against uniques of the independently read base.
  // Never infer an item from a missing line or overwrite another known base.
  for(let n=0;n<Math.min(5,lines.length-1);n++) {
    const title=key(lines[n]), base=key(lines[n+1])
    if(!title || !base || /[:%]/.test(lines[n]+lines[n+1])) continue
    const exact=items.get(title)?.filter(x=>x.namespace==='UNIQUE')??[]
    const near=(a:string,b:string)=>a===b || (a.length>=6 && Math.abs(a.length-b.length)<=2 &&
      distance(a,b)<=(b.length>=13?2:1))
    const pool=exact.length?exact:uniqueByBase.get(base)??[]
    const hits=pool.filter(x=>near(title,key(x.name)) &&
      (base===key(x.unique.base) || (!baseIndex.has(base) && near(base,key(x.unique.base)))))
    if(hits.length && new Set(hits.map(x=>x.name+'|'+x.unique.base)).size===1) {
      lines[n]=hits[0].name
      lines[n+1]=hits[0].unique.base
      break
    }
  }
  const candidates=lines.slice(0,6).map((line,i)=>({i,entries:listingNote(line)?[]:dictionary(line)})).filter(x=>x.entries.length)
  if(!candidates.length) return
  let {i,entries}=candidates[0]
  const next=lines[i+1] && (baseIndex.get(key(lines[i+1]))??dictionary(lines[i+1]).find(x=>x.namespace==='ITEM'))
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
  let partialElemental=''
  const granted:string[]=[]
  const raw:string[]=[]
  const requirements:string[]=[]
  const itemLevel:string[]=[]
  const sockets:string[]=[]
  let apsCorrected=false
  const affixes:string[]=[]
  const flags:string[]=[]
  const unread:string[]=[]
  let missed=0
  for(let n=i+1;n<lines.length;n++) {
    const source=lines[n].match(/\s+\((rune|augment|implicit|enchant|fractured|desecrated|crafted|scourge)\)$/i)
    const tag=source?.[1].toLowerCase()
    const rune=tag==='rune'||tag==='augment'
    const line=source?lines[n].slice(0,source.index):lines[n]
    if(/^(twice corrupted|unmodifiable)$/i.test(line)) {
      flags.push(line.toLowerCase().replace(/^./,c=>c.toUpperCase()))
      continue
    }
    if(unique && affixes.length && /^["'“‘]/.test(line)) break
    if(/^mirrored$/i.test(line)) {flags.push('Mirrored'); continue}
    if(/^sanctified$/i.test(line)) {flags.push('Sanctified'); continue}
    if(/^corrupted$/i.test(line)) {flags.push('Corrupted'); continue}
    if(/^unidentified$/i.test(line)) {flags.push('Unidentified'); continue}
    if(listingNote(line) || /^~|^\(?[a-z]\/o\b/i.test(line)) break
    // The skill icon can become a stray character in front of Grants Skill.
    if (/^cost\s*:?$/i.test(line) && lines[n+1]?.match(/\btribute\b/i)) break
    const grant=line.match(/^(?:\S{1,2}\s+)?(grants skill:\s*level\s+\d+\s+.+)$/i)
    if(grant) {
      const skill=mod(grant[1],false,ModifierType.Skill)
      if(skill) { granted.push(skill); continue }
    }
    const pair = line.match(/^([^:]{1,42}):\s*(.+)$/)
    if(pair && properties.has(key(pair[1].split('(')[0]))) {
      const field=properties.get(key(pair[1].split('(')[0]))
      let value=pair[2].replace(/\b(level|strength|dexterity|intelligence|str|dex|int)\b/gi,w=>w[0].toUpperCase()+w.slice(1).toLowerCase())
      if(field==='Sockets' && /^[1-9]$/.test(value)) value=Array(Number(value)).fill('S').join(' ')
      if(field==='Quality') value=value.replace(/\s*\(augmented\)$/i,'')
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
          if(field==='Elemental Damage') partialElemental=value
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
      .replace(/(\d)0\/[o0](?=\s)/gi,'$1%')
      .replace(/\bfiask\b/gi,'Flask')
      .replace(/\bdamace\b/gi,'Damage')
    if(/^\+?\d+ to maximum sockets$/i.test(text)) {
      affixes.push(text.split(' ')[0]+' to maximum Sockets (implicit)')
      continue
    }
    // Resolve a fused "5 TO" only when both endpoints agree with the
    // displayed elemental range after earlier contributions of this type.
    const fused=text.match(/^adds s\s*to (\d+) (fire|cold|lightning) damage$/i)
    let corrected=text
    if(fused) {
      let lo=5, hi=Number(fused[1])
      for(const prev of affixes) {
        const pair=prev.replace(' (rune)','').match(/^Adds (\d+) to (\d+) (Fire|Cold|Lightning) Damage$/i)
        if(pair && pair[3].toLowerCase()===fused[2].toLowerCase()) {
          lo+=Number(pair[1]); hi+=Number(pair[2])
        }
      }
      if(raw.some(r=>r.startsWith('Elemental Damage: ') && r.slice(18).split(', ').includes(lo+'-'+hi)))
        corrected=text.replace(/^adds s\s*to/i,'Adds 5 to')
    }
    const augment=rune && mod(corrected,true,ModifierType.Augment)
    const enchant=rune && !augment && mod(corrected,true,ModifierType.Enchant)
    const tagged=tag && !rune && mod(corrected,true,tag as ModifierType)
    const inherent=!tag && rarity==='Normal' && !base.map && mod(corrected,false,ModifierType.Implicit)
    const stat=tagged ? tagged+' ('+tag+')' : augment ? augment+' (rune)' : enchant ? enchant+' (enchant)' :
      inherent ? inherent+' (implicit)' : mod(corrected,true)
    if(!stat) {
      // A long stat can wrap across several screen lines. Consume the next
      // fragment only if the entire translation is an exact dictionary match.
      let joined=text, wrapped=false
      for(let end=n+1;end<lines.length && joined.length<180;end++) {
        const part=lines[end]
        if(listingNote(part) || part.includes(':') || mod(part)) break
        joined+=' '+part
        const complete=mod(joined)
        if(complete) {affixes.push(complete); n=end; wrapped=true; break}
      }
      if(wrapped) continue
      const recovered=clippedStat(corrected)
      if(recovered) {affixes.push(recovered); continue}
      // Split a pair of joined modifiers only when both full translations match.
      const pieces=text.split(/\s+(?=[+-]?\d+(?:\.\d+)?%?\s+)/)
      if(pieces.length===2) {
        const first=mod(pieces[0]), second=mod(pieces[1])
        if(first && second) { affixes.push(first,second); continue }
      }
    }
    if(stat) affixes.push(stat)
    else if (!currency&&!gem && /\d/.test(line) && /[a-z]{3}/i.test(line) && !/^requires|^level|^quality/i.test(line)) {missed++; unread.push(partialLabel(line)??line)}
  }
  const exactBase=key(lines[i])===key(base.name)
  const classLine=lines.slice(i+1,i+4).some(s=>key(s)===key(category) || key(s)===key(categories.get(category)??''))
  const plain=rarity==='Normal' && !missed && (raw.some(r=>/^(Armour|Energy Shield|Evasion Rating|Physical Damage|Elemental Damage|Block Chance):/.test(r)) ||
    (exactBase && !base.map && (classLine || requirements.length>0 || itemLevel.length>0) &&
      affixes.every(s=>/ \((implicit|rune|enchant)\)$/.test(s))))
  if(!plain&&!currency&&!gem&&!unique && !base.map && !granted.length && !affixes.length && !flags.includes('Unidentified')) return
  // A fuzzy currency/gem must have independent evidence from the tooltip.
  if((currency||gem) && !raw.length && !affixes.length && !input.some(l=>dictionary(clean(l)).length))
    return
  if(rarity==='Normal' && affixes.length && !base.map && !plain) return
  if(rarity==='Normal' && base.map) rarity='Rare'
  const name=magic?.title ?? [label,base.name].filter(Boolean).join('\n')
  const itemClass=categories.get(category) ?? (gem?'Gems':category+'s')
  // An untrusted or missing rate cannot support a DPS filter. Keep the
  // explicit mods rather than multiplying by zero or a guessed attack speed.
  if(!raw.some(l=>l.startsWith('Attacks per Second: '))) {
    for(let n=raw.length-1;n>=0;n--) if(/^(Physical|Elemental) Damage:/.test(raw[n])) raw.splice(n,1)
  }
  // A dropped range separator can leave a joined string of digits. Recover
  // only from exact local rolls with an independent intact range as anchor.
  if(partialElemental && raw.some(l=>l.startsWith('Attacks per Second: ')) &&
     !raw.some(l=>l.startsWith('Elemental Damage: '))) {
    const totals=new Map<string,number[]>()
    for(const line of affixes) {
      const pair=line.replace(' (rune)','').match(/^Adds (\d+) to (\d+) (Lightning|Fire|Cold) Damage$/i)
      if(!pair) continue
      const sum=totals.get(pair[3])??[0,0]
      totals.set(pair[3],[sum[0]+Number(pair[1]),sum[1]+Number(pair[2])])
    }
    const exact=[...totals.values()].map(v=>v.join('-'))
    const pieces=partialElemental.split(', ')
    const fixed=pieces.map(p=>exact.find(v=>v===p || (/^\d+$/.test(p) && distance(v.replace('-',''),p)<=1)))
    if(pieces.length>1 && pieces.length===exact.length && pieces.some(p=>exact.includes(p)) &&
       fixed.every(Boolean) && new Set(fixed).size===exact.length) {
      raw.push('Elemental Damage: '+fixed.join(', '))
      missed--
    }
  }
  const implicit=affixes.findIndex(s=>s.endsWith(' (implicit)'))
  const runeLines:string[]=[], enchantLines:string[]=[], implicitLines:string[]=[], explicitLines:string[]=[]
  for(const [idx,line] of affixes.entries()) {
    if(line.endsWith(' (rune)')) runeLines.push(line)
    else if(line.endsWith(' (enchant)')) enchantLines.push(line)
    else if(line.endsWith(' (implicit)')) implicitLines.push(line)
    else if(idx<implicit && mod(line,false,ModifierType.Augment))
      runeLines.push(line+' (rune)')
    else explicitLines.push(line)
  }
  const scourge=explicitLines.filter(l=>l.endsWith(' (scourge)'))
  const sections=[enchantLines,runeLines,implicitLines,scourge,explicitLines.filter(l=>!l.endsWith(' (scourge)'))]
  const blocks=[raw,requirements,sockets,itemLevel,granted,...sections,flags]
  const parts=[['Item Class: '+itemClass,'Rarity: '+rarity,name],...blocks.slice(0,-1),...flags.map(f=>[f])].filter(x=>x.length)
  if(parts.length<2 && currency) parts.push(['Stack Size: 1/1'])
  if(parts.length<2) return
  const text=parts.map(x=>x.join('\n')).join('\n--------\n')+'\n'
  // A single malformed OCR candidate must never abort the other tooltip columns.
  let parsed
  try { parsed=parseClipboard(text) } catch { /* exact commodity fallback below */ }
  if(!parsed?.isOk() && !currency && base.namespace!=='GEM') return
  if(affixes.length && !parsed?._unsafeUnwrap().statsByType.length) return
  const stack=lines.slice(i+1).map(l=>l.match(/^Stack Size\s*:\s*(\d+)\s*\/\s*(\d+)$/i)).filter(Boolean)
  const count=stack.length===1 && +stack[0]![1]>0 && +stack[0]![1]<=+stack[0]![2] && +stack[0]![2]<=99999 ? +stack[0]![1] : null
  return {text,blocks,rarity,missed,unread,ranges:observedRolls(input),tiers:observedTiers(input),affixes:affixes.length,apsCorrected,name:base.name,count}
}

type ScreenItem=NonNullable<ReturnType<typeof fromScreen>>

// Keep EE2 sections separate. Reject conflicting rolls even on identically
// named items, and require a shared modifier before importing more affixes.
export function mergeInspection(main:ScreenItem,alt:ScreenItem) {
  const shape=(line:string)=>line.includes(':')?line.split(':')[0]:norm(line)
  const blocks=main.blocks.map(lines=>lines.slice())
  const mods=main.blocks.slice(4,-1).flat()
  const shared=alt.blocks.slice(4,-1).flat().some(l=>mods.includes(l))
  for(const [i,lines] of alt.blocks.entries()) {
    for(const [position,line] of lines.entries()) {
      if(blocks[i].includes(line)) continue
      if(main.blocks[i].some(l=>shape(l)===shape(line))) return
      if(i>=4 && !shared) continue
      if(i>=4 && mods.some(l=>l.split(' (')[0]===line.split(' (')[0])) continue
      const next=lines.slice(position+1).find(l=>blocks[i].includes(l))
      if(next) blocks[i].splice(blocks[i].indexOf(next),0,line)
      else blocks[i].push(line)
    }
  }
  const flags=blocks.pop()!
  const parts=[main.text.split('\n--------\n')[0],...blocks.filter(b=>b.length).map(b=>b.join('\n')), ...flags]
  const text=parts.join('\n--------\n')+'\n'
  try {
    const parsed=parseClipboard(text)
    if(!parsed.isOk()) return
    const original=parseClipboard(main.text)._unsafeUnwrap()
    if(parsed._unsafeUnwrap().statsByType.length<original.statsByType.length) return
  } catch { return }
  main.text=text
  main.tiers.push(...alt.tiers)
  for(const range of alt.ranges) {
    const prior=main.ranges.find(r=>r.name===range.name && r.value===range.value)
    if(!prior) main.ranges.push(range)
  }
}

// Port of MaxOverlay-POE2 v1.2.1, maxoverlay.py resolve_fullscreen.
// Copyright (c) 2026 MaxDistroyer. MIT; see upstream/MAXOVERLAY-LICENSE.
// Use the local EE2 dictionary with bounded fuzzy matching and require a
// valid item before a query can leave the app.
export type PositionedLine = {augment?:boolean,text:string,x:number,y:number,w:number,h:number}
export type Pointer = {x:number,y:number}
// The blue-channel pass supplies only validated stat lines on the same frame.
function recoverRows(input:PositionedLine[], extra:PositionedLine[]) {
  const merged=input.map(l=>({...l}))
  // At the top screen edge the first pass may lose the name and a few
  // leading base letters. Require an independent adjacent title and a
  // unique long suffix before replacing a possible magic-item reading.
  for(const row of merged) {
    if(row.y>3*row.h || !/^[A-Z]+ [A-Z]+$/.test(row.text) || dictionary(row.text).length) continue
    const suffix=key(row.text)
    if(suffix.length<12) continue
    const bases=[...baseIndex.entries()].filter(([id,b])=>b.craftable && id.endsWith(suffix) &&
      id.length>suffix.length && id.length<=suffix.length+3)
    if(bases.length!==1) continue
    const above=(l:PositionedLine)=>l.y<row.y && Math.abs(l.y+l.h-row.y)<row.h &&
      Math.abs(l.x+l.w/2-row.x-row.w/2)<row.w/3 && /^[a-z'-]{3,} [a-z'-]{3,}$/i.test(l.text)
    const primary=input.filter(above)
    const titles=primary.length ? primary : extra.filter(above)
    if(titles.length!==1) continue
    const mods=input.filter(l=>l.y>row.y && l.y<row.y+30*row.h &&
      Math.abs(l.x+l.w/2-row.x-row.w/2)<row.w/2 && mod(clean(l.text),true))
    if(mods.length<4) continue
    row.text=bases[0][1].name
    if(!primary.length) merged.push(titles[0])
  }
  // The colour pass can separate a weapon property from its numeric value.
  // Match both coordinates and the property family before replacing bad OCR.
  for(const label of extra) {
    const header=clean(label.text).match(/^(Physical Damage|Attacks per Second):\s*(.*)$/i)
    if(!header) continue
    const physical=/^physical/i.test(header[1])
    const valid=physical?/^\d{1,5}-\d{1,5}$/:/^[0-7][.,]\d{1,2}$/
    const neighbours=extra.filter(v=>Math.abs(v.y-label.y)<label.h*.5 &&
      v.x>=label.x+label.w-2 && v.x-label.x-label.w<label.h*1.5 && valid.test(v.text))
    const value=header[2] || (neighbours.length===1 ? neighbours[0].text : '')
    if(!valid.test(value)) continue
    const family=physical?/^physical\s+dam/i:/^attacks\s+per/i
    const old=merged.find(v=>Math.abs(v.y-label.y)<label.h*.6 && Math.abs(v.x-label.x)<label.h*2 && family.test(v.text))
    if(old && !valid.test(old.text.split(':')[1]?.trim()??'')) old.text=header[1]+': '+value
  }
  for(const row of extra) {
    const text=clean(row.text)
    if(!/\d/.test(text) || !mod(text)) continue
    const matches=merged.filter(l=>Math.abs(l.y+l.h/2-row.y-row.h/2)<Math.max(row.h,l.h)*.55 &&
      Math.abs(l.x+l.w/2-row.x-row.w/2)<Math.max(28,row.w*.25))
    if(!matches.length) merged.push(row)
    else if(matches.length===1 && !mod(clean(matches[0].text)) && !matches[0].text.includes(':')) {
      const current=matches[0]
      if(mod(clean(current.text),true) && current.text.match(/\d+/g)?.join()!==text.match(/\d+/g)?.join()) continue
      merged[merged.indexOf(current)]={...row,augment:current.augment}
    }
  }
  return merged
}
const runeNames=new Map(catalog.runes.map(n=>[key(n),n] as const))
// Rewards are right aligned. Use their printed amounts, not fixed row heights.
export function runeshapeRewards(input:PositionedLine[], pointer?:Pointer) {
  if(!pointer) return
  const titles=input.filter(r=>/rune\s*shape\s*combinations/i.test(r.text))
  const names=new Map([...catalog.commodities,...catalog.runes].map(n=>[key(n),n] as const))
  const hits=input.flatMap(r=>{
    const m=r.text.trim().match(/^([1-9]\d{0,2}|[Il])[x×]\s*(.+)$/i)
    if(!m || r.h<=0) return []
    const name=names.get(key(m[2]))
    if(!name) return []
    return [{name,count:Number(m[1])||1,right:r.x+r.w,cy:r.y+r.h/2,h:r.h}]
  })
  for(const a of hits.sort((a,b)=>a.cy-b.cy)){
    const col=hits.filter(b=>Math.abs(a.right-b.right)<2*Math.max(a.h,b.h))
    const h=col.map(b=>b.h).sort((a,b)=>a-b)[Math.floor(col.length/2)]
    const titled=titles.some(t=>t.y<a.cy && a.cy-t.y<12*h && Math.abs(t.x+t.w/2-a.right)<24*h)
    if(!titled && (col.length<3 || !col.some(b=>/Saga$|Rune/i.test(b.name)))) continue
    if(pointer.x>a.right+h*2 || pointer.x<a.right-h*35 || pointer.y<col[0].cy-h*5 ||
       pointer.y>col[col.length-1].cy+h*2) continue
    const focused=col.filter(b=>Math.abs(b.cy-pointer.y)<h*.85)
    return (focused.length===1 ? focused : col).map(({name,count})=>({name,count}))
  }
}

export function tooltipColumns(input:PositionedLine[], pointer?:Pointer, extra?:PositionedLine[]):string[][] {
  index()
  input=recoverRows(input,extra??[])
  const rows=input.filter(l=>l.h>0 && l.w>0 && l.text.length<180)
    .map(l=>({...l,cx:l.x+l.w/2,cy:l.y+l.h/2,original:l.text,text:clean(l.text)})).sort((a,b)=>a.y-b.y)
  // A runeshape recipe holds the quantity outside the tooltip. Match the
  // centred Rune class to its exact title, never just a recipe or a price.
  const runeTips=rows.flatMap(title=>{
    const name=runeNames.get(key(title.text))
    if(!name || rows.some(r=>listingUI(r.text) && Math.abs(r.cy-title.cy)<170 && Math.abs(r.cx-title.cx)<220)) return []
    const rune=rows.find(r=>/^rune$/i.test(r.text) && Math.abs(r.cx-title.cx)<title.h*3 &&
      r.cy>title.cy && r.cy-title.cy<title.h*4)
    if(!rune) return []
    const body=rows.filter(r=>r.cy>rune.cy && r.cy<rune.cy+title.h*13 && Math.abs(r.cx-title.cx)<title.h*5)
    if(!body.some(r=>/^(limited to|requires|place into an empty)/i.test(r.text))) return []
    const recipe=rows.some(r=>/^1[x×]\s*/i.test(r.original) && key(r.original.replace(/^1[x×]\s*/i,''))===key(name)
      && r.cy>title.cy && r.cy<title.cy+title.h*18 && Math.abs(r.cx-title.cx)<title.h*45)
    if(pointer && !recipe && (Math.abs(pointer.x-title.cx)>title.h*20 || Math.abs(pointer.y-title.cy)>title.h*20)) return []
    const stack=body.find(r=>/^stack size\s*:/i.test(r.text))
    return [{name,recipe,stack:stack?.text}]
  })
  if(runeTips.length===1 && (runeTips[0].recipe || pointer))
    return [[runeTips[0].name,'Rune',runeTips[0].stack??'Stack Size: 1/1']]
  // The tier can be a separate OCR box far from the centred tooltip text.
  for(const marker of rows.filter(r=>tierHeader(r.original) && r.w<r.h*6)) {
    const same=rows.filter(r=>r!==marker && Math.abs(r.cy-marker.cy)<r.h*.55 &&
      Math.abs(r.cx-marker.cx)<r.w/2+r.h*20 && mod(r.text,true))
    if(same.length!==1) continue
    const row=same[0]
    row.original='T'+tierHeader(marker.original)![1]+' '+row.original
    rows.splice(rows.indexOf(marker),1)
  }
  // A property label and its coloured value can be separate WinRT lines.
  for(const a of rows.filter(r=>r.text.endsWith(':') && properties.has(key(r.text)) &&
    !/^(Elemental Damage|Requires|Stack Size):$/i.test(r.text))) {
    const values=rows.filter(b=>Math.abs(b.cy-a.cy)<a.h*.55 && b.x>=a.x+a.w-2 && b.x-a.x-a.w<a.h*1.6 &&
      /^\+?\d+(?:[.,–—-]\d+)?(?:%|0\/[o0])?$/i.test(b.text))
    if(values.length!==1) continue
    const b=values[0]
    a.text=clean(a.text+' '+b.text)
    a.w=b.x+b.w-a.x
    a.cx=a.x+a.w/2
    rows.splice(rows.indexOf(b),1)
  }
  // Coloured ranges can start slightly above their label. Join by geometry
  // before the column detector discards short, off-centre fragments.
  for(const a of rows.filter(r=>/^Elemental Damage:/i.test(r.text))) {
    const ranges=rows.filter(b=>/^,?\s*\d{1,5}\s*[-–—]\s*\d{1,5}$/.test(b.text)
      && Math.abs(b.cy-a.cy)<a.h*.5 && b.x>=a.x+a.w-2).sort((x,y)=>x.x-y.x)
    for(const b of ranges) {
      if(b.x-a.x-a.w>a.h*1.5 || !rows.includes(b)) break
      a.text+=(/\d$/.test(a.text)?', ':' ')+b.text.replace(/^,\s*/,'')
      a.w=b.x+b.w-a.x
      a.cx=a.x+a.w/2
      rows.splice(rows.indexOf(b),1)
    }
  }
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
  // A linked item's tooltip can open above the chat log. Do not mix messages into its modifiers.
  if(pointer && rows.some(r=>Math.abs(r.cy-pointer.y)<r.h*3 && pointer.x>=r.x-40 &&
      pointer.x<=r.x+r.w+40 && /^(?:[#$%@!]|\[\d+:\d+|[\w-]{2,30}\s*:)/.test(r.original) &&
      !properties.has(key(r.original.split(':')[0])))) {
    const messages=rows.filter(r=>/^(?:[#$%@!]|\[\d+:\d+|[\w-]{2,30}\s*:)/.test(r.original) &&
      !properties.has(key(r.original.split(':')[0])) && Math.abs(r.cy-pointer.y)<r.h*14)
    for(const msg of messages) rows.splice(rows.indexOf(msg),1)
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
    const near=rows.filter(l=>l.y>=name.y-name.h && Math.abs(l.cx-name.cx)<360)
    const previous=rows.filter(l=>l.y<name.y && Math.abs(l.cx-name.cx)<Math.max(28,name.w/2)
      && Math.abs(l.y+l.h-name.y)<l.h*1.8 && l.text.length<65 && !/[0-9%:]/.test(l.text)).pop()
    if(previous && !dictionary(previous.text).length && !near.includes(previous)) near.unshift(previous)
    const tip:string[]=[]
    let explicitSeen=false
    let bottom:number|undefined
    let left=name.x, right=name.x+name.w, top=name.y
    for(const l of near) {
      if (isCoin && l.y<name.y && dictionary(l.text).length) continue
      if (bottom!=null && l.y-bottom>Math.max(130,name.h*6)) break
      if (l!==name && l!==previous && Math.abs(l.cx-name.cx)>Math.max(74,l.w/2+24,name.w/2)) continue
      if (l!==name && l!==previous && l.y>name.y && dictionary(l.text).length &&
        !(dictionary(name.text).some(x=>x.namespace==='UNIQUE') && l.y<=name.y+name.h*2.8)) break
      const rawLine=/\d\s*\(\s*[+-]?\d|^T\d+\s/i.test(l.original) ? l.original : l.text
      const isAugment=!explicitSeen && l.augment && !l.text.includes(':') && /\d/.test(l.text)
      tip.push(isAugment ? rawLine+' (rune)' : rawLine)
      if(!isAugment && !l.text.includes(':') && /\d/.test(l.text) && mod(l.text)) explicitSeen=true
      left=Math.min(left,l.x)
      right=Math.max(right,l.x+l.w)
      top=Math.min(top,l.y)
      visited.add(l)
      bottom=Math.max(l.y+l.h,bottom??0)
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
