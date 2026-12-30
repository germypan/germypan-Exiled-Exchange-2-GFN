import { createRequire } from 'node:module'
import { resolve, join } from 'node:path'
import { mkdtempSync, rmSync, mkdirSync, readFileSync, writeFileSync, copyFileSync } from 'node:fs'
import { createHash } from 'node:crypto'
import { pathToFileURL } from 'node:url'

const renderer = resolve(process.env.EE2_ROOT || 'upstream/ee2', 'renderer')
const require = createRequire(join(renderer, 'package.json'))
const out = resolve('src/Windows/Generated')
mkdirSync(out, { recursive: true })
// Apply the English data delta from Kvan7/Exiled-Exchange-2 (revision in
// league-data.json) and exact Trade entries without changing the pinned renderer.
// Integer entries refer to zero-based rows of the verified upstream snapshot.
const league=JSON.parse(readFileSync('engine/league-data.json','utf8'))
const data=join(renderer,'public/data')
const generated=join(out,'league')
mkdirSync(join(generated,'en'),{recursive:true})
for (const name of ['items','stats']) {
  const base=readFileSync(join(data,'en',name+'.ndjson'),'utf8').trim().split(/\r?\n/)
  if(createHash('sha256').update(base.join('\n')).digest('hex')!==league.sourceHashes[name]) throw Error('Wrong EE2 base: '+name)
  const lines=league[name].map(row=>{
    if(typeof row!=='number') return JSON.stringify(row)
    if(!base[row]) throw Error('Invalid EE2 snapshot index')
    return base[row]
  })
  writeFileSync(join(generated,'en',name+'.ndjson'),lines.join('\n')+'\n')
}
// Use EE2's own indexer on the staged files, leaving all upstream files intact.
const temp=mkdtempSync(join(renderer,'.orb-index-'))
try {
  const indexer=readFileSync(join(renderer,'src/assets/make-index-files.mjs'),'utf8')
    .replace(/const LANGUAGES = \[[\s\S]*?\];/, 'const LANGUAGES = ["en"];')
    .replace('const __dirname = path.dirname(fileURLToPath(import.meta.url));',
      'const __dirname = '+JSON.stringify(generated)+';')
    .replaceAll('../../public/data','.')
  const script=join(temp,'index.mjs')
  writeFileSync(script,indexer)
  const {makeIndexFiles}=await import(pathToFileURL(script))
  makeIndexFiles()
} finally { rmSync(temp,{recursive:true,force:true}) }
const files = ['item-drop.json','patrons.json','en/items.ndjson','en/stats.ndjson',
  'en/items-name.index.bin','en/items-ref.index.bin','en/stats-ref.index.bin','en/stats-matcher.index.bin']
const modules = {
  '../client-string-loader': `import en from ${JSON.stringify(join(data,'en/client_strings.js'))}
    export const loadClientStrings = async () => en`,
  '@/web/Config': `export const AppConfig = () => ({ language:'en', realm:'poe2', savedAugments:[], searchStatRange:10, apiLatencySeconds:1 })
    export const poeWebApi = () => 'www.pathofexile.com'`,
  '@/web/background/IPC': `import items from ${JSON.stringify(join(renderer,'specs/data/items.json'))}
    import stats from ${JSON.stringify(join(renderer,'specs/data/stats.json'))}
    export const Host = { proxy: async url => {
      const file = {'www.pathofexile.com/api/trade2/data/items':items,'www.pathofexile.com/api/trade2/data/stats':stats}[url]
      if (!file) throw new Error('No network in parser')
      return {text:async()=>JSON.stringify(file)}
    }}`,
  '@/web/background/Prices': `export const CoreCurrency = {}, DivCurrency = {}, displayRounding = () => {}, usePoeninja = () => {}`
}
const sources = files.map((name,i)=>`import data${i} from ${JSON.stringify(join(name.startsWith('en/')?generated:data,name))}`).join('\n')
// Reuse the pinned EE2 component's link builder with the already serialized
// trade request. No Vue runtime or unrelated component state is needed.
const tradeSource=readFileSync(join(renderer,'src/web/price-check/trade/TradeListing.vue'),'utf8').replaceAll('\r\n','\n')
const makeTradeLink=tradeSource.match(/function makeTradeLink\(\) \{[\s\S]*?\n    \}/)?.[0]
if(!makeTradeLink?.includes('createTradeRequest(')) throw new Error('Unsupported EE2 trade link builder')
const bundle = await require('esbuild').build({
  stdin: { contents: sources + '\n' + `import { run } from './engine/orbscope.ts'
    const assets = {${files.map((name,i)=>JSON.stringify('/data/'+name)+':data'+i).join(',')}}
    globalThis.fetch = async path => {
      const file = assets[path]
      if (!file) throw new Error('No network in parser')
      return {text:async()=>file,json:async()=>file,arrayBuffer:async()=>file.buffer}
    }
    import {getTradeEndpoint} from '@/web/price-check/trade/common'
    import {DateTime} from 'luxon'
    globalThis.orbQuery = async request=>{
      if(!request.tradeView) return run(request)
      const props={filters:{trade:{league:encodeURIComponent(request.league)}}}
      const searchResult={value:request.id?{id:request.id}:null}
      const createTradeRequest=()=>request.body
      ${makeTradeLink}
      const url=makeTradeLink()
      const q=url.indexOf('?q=')
      return {url:q<0?url:url.slice(0,q+3)+encodeURIComponent(url.slice(q+3)),
        listed:request.indexed.map(stamp=>stamp ? DateTime.fromISO(stamp).setLocale('en').toRelative({style:'short'})??'—' : '—')}
    }`, resolveDir: process.cwd(), loader:'ts' },
  bundle: true, outfile: join(out,'engine.js'), format: 'iife', platform:'node', target:'node24',
  minify:true, legalComments:'external', metafile:true,
  define:{'import.meta.env.BASE_URL':'"/"','process.env.NODE_ENV':'"production"','import.meta.vitest':'undefined'},
  alias:{'@':join(renderer,'src')}, nodePaths:[join(renderer,'node_modules')],
  loader:{'.ndjson':'text','.bin':'binary','.traineddata':'binary'},
  plugins:[{name:'orbscope',setup(build){
    // Only use EE2's compact parser on compact input. Advanced tooltips may
    // include explanatory text that would otherwise count as another affix.
    // Patch only the in-memory copy, and fail if the pinned entry point changes.
    build.onLoad({filter:/[\\/]parser[\\/]Parser\.ts$/}, args=>{
      const source = readFileSync(args.path,'utf8').replaceAll('\r\n','\n')
      const target = 'if (!recognizedLine) {\n    return "SECTION_SKIPPED";'
      if (source.split(target).length !== 2) throw new Error('Parser EE2 non compatibile')
      // The compact parser otherwise splits reconstructed multi-line stats again.
      // Consume consecutive lines only for an exact dictionary translation.
      const single='for (const statLines of section) {'
      if(source.split(single).length!==2) throw Error('Unexpected compact stat parser')
      const grouped=source.replace(single,String.raw`for (let pos=0; pos<section.length; pos++) {
        let statLines=section[pos]
        if(!tryParseTranslation({string:statLines,unscalable:false},ModifierType.Explicit)){
          for(let end=pos+1;end<Math.min(section.length,pos+4);end++){
            const combined=section.slice(pos,end+1).join("\n")
            if(tryParseTranslation({string:combined,unscalable:false},ModifierType.Explicit)){
              statLines=combined
              pos=end
              break
            }
          }
        }`)
      return {contents:grouped.replace(target, 'if (!recognizedLine) {\n    if (item.rawText.split(/\\r?\\n/).some(line=>isModInfoLine(line))) return "SECTION_SKIPPED";\n    return parseModifiersPoe2(section, item);'),loader:'ts'}
    })
    build.onResolve({filter:/.*/}, args => Object.hasOwn(modules,args.path) ? {path:args.path,namespace:'adapter'} : null)
    build.onLoad({filter:/.*/,namespace:'adapter'},args=>({contents:modules[args.path],resolveDir:renderer}))
  }}]
})
const packages = new Set()
for (const file of Object.keys(bundle.metafile.inputs)) {
  const name = file.replaceAll('\\','/').split('node_modules/').pop()
  if (name !== file.replaceAll('\\','/')) packages.add(name.split('/').slice(0,name.startsWith('@')?2:1).join('/'))
}
const notices = []
for (const name of [...packages].sort()) {
  const dir = join(renderer,'node_modules',name==='vue-demi'?'@vueuse/core/node_modules/vue-demi':name)
  const pkg = JSON.parse(readFileSync(join(dir,'package.json'),'utf8'))
  const license = (await import('node:fs')).readdirSync(dir).find(f=>/^licen[cs]e(\..*)?$/i.test(f))
  if (!license) throw new Error('Licenza mancante: '+name)
  notices.push(name+' '+pkg.version+' ('+pkg.license+')\n'+readFileSync(join(dir,license),'utf8'))
}
writeFileSync(join(out,'ENGINE-LICENSES.txt'),notices.join('\n\n'))
if (process.platform === 'win32') {
  const sha = createHash('sha256').update(readFileSync(process.execPath)).digest('hex')
  if (sha !== '48d1892809ac34d21aed7b21b3fbf6d6a4273b34a6637215e02f2d8fcefcb38e') throw new Error('Node Windows x64 inatteso')
  copyFileSync(process.execPath,join(out,'node.exe'))
}
