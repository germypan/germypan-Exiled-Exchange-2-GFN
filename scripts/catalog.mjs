import {readFileSync,writeFileSync} from 'node:fs'
// Use the official trade2/data/items and trade2/data/static snapshots.
// Accept both raw API responses and the extracted result arrays.
const read=path=>{const data=JSON.parse(readFileSync(path,'utf8'));return data.result??data}
const groups=read(process.argv[2]), exchange=read(process.argv[3])
const items=groups.flatMap(g=>g.entries.map(({type,name,disc})=>({category:g.id,type,name,disc})))
if(items.length<4000||items.some(x=>!x.type||!x.category)) throw Error('Incomplete item data')
const fragments=new Set(exchange.find(g=>g.id==='Fragments').entries.filter(e=>e.image).map(e=>e.text))
for(const row of items) {
  if(row.category==='map' && !row.name && !/Waystone|Tablet|Barya|Logbook|Inscribed Ultimatum/.test(row.type) ||
     row.category==='currency' && /Reliquary Key|^Cryptic Key$| Splinter$/.test(row.type)) fragments.add(row.type)
}
if(fragments.size<35) throw Error('Incomplete fragment data')
const icons=exchange.filter(g=>!['Waystones','UncutGems'].includes(g.id))
  .flatMap(g=>g.entries.filter(e=>e.image?.startsWith('/gen/image/') && e.image.endsWith('.png'))
    .map(e=>({name:e.text,path:e.image})))
const commodities=new Set([...fragments,...icons.map(e=>e.name),...items
  .filter(e=>!e.name&&!e.disc&&['currency','wombgift'].includes(e.category)).map(e=>e.type)])
const runes=exchange.find(g=>g.id==='Runes').entries.filter(e=>e.image).map(e=>e.text)
writeFileSync('engine/trade-catalog.json','{\n"runes":'+JSON.stringify(runes)+',\n"commodities":'+JSON.stringify([...commodities].sort())+',\n"icons":'+JSON.stringify(icons)+',\n"fragments":'+JSON.stringify([...fragments].sort())+',\n"items":[\n'+items.map(x=>JSON.stringify(x)).join(',\n')+'\n]}\n')
console.log(items.length,fragments.size)
