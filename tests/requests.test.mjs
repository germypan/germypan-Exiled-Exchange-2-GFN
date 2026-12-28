import { strict as assert } from 'node:assert'
import { readFileSync } from 'node:fs'
import '../src/Windows/Generated/engine.js'

try {
  const cases=JSON.parse(readFileSync(process.env.GFN_DATA+'/reference.json','utf8'))
  assert.ok(cases.length>=16 && cases.some(c=>c.id==='filters.preset_base_item'))
  for(const {text,name,all,id,active,body} of cases) {
    const options={all,preset:id===active?undefined:id}
    const q=await globalThis.orbQuery({text,league:'Standard',options})
    if(!all){
      const live=await globalThis.orbQuery({text,league:'Standard',options,grouped:true})
      assert.deepEqual(JSON.parse(JSON.stringify(live.body)),body,name+' live '+id)
      const edits=live.mods.map(m=>({index:m.index,enabled:m.enabled,min:m.min==null?null:Number(m.min),max:m.max==null?null:Number(m.max)}))
      const applied=await globalThis.orbQuery({text,league:'Standard',options,grouped:true,edits})
      assert.deepEqual(JSON.parse(JSON.stringify(applied.body)),body,name+' apply '+id)
      if(name==='UniqueItem') assert.equal(live.autoSearch,true)
      if(name==='RareItem') assert.equal(live.autoSearch,false)
    }
    assert.equal(q.active,id,name)
    assert.deepEqual(JSON.parse(JSON.stringify(q.body)),body,name+' '+id+' all='+all)
  }
  console.log(cases.length+' item search requests match EE2')
  process.exit(0)
} catch(error) { console.error(error); process.exit(1) }
