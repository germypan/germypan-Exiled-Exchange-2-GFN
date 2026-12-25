import { strict as assert } from 'node:assert'
import { readFileSync } from 'node:fs'
import '../src/Windows/Generated/engine.js'

try {
  const cases=JSON.parse(readFileSync(process.env.GFN_DATA+'/reference.json','utf8'))
  assert.ok(cases.length>=16 && cases.some(c=>c.id==='filters.preset_base_item'))
  for(const {text,name,all,id,active,body} of cases) {
    const options={all,preset:id===active?undefined:id}
    const q=await globalThis.orbQuery({text,league:'Standard',options})
    assert.equal(q.active,id,name)
    assert.deepEqual(JSON.parse(JSON.stringify(q.body)),body,name+' '+id+' all='+all)
  }
  console.log(cases.length+' item search requests match EE2')
  process.exit(0)
} catch(error) { console.error(error); process.exit(1) }
