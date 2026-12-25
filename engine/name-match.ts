// Adapt the word index in MaxOverlay-POE2 (maxoverlay.py, build_index / _fast_best).
// Copyright (c) 2026 MaxDistroyer. MIT; see upstream/MAXOVERLAY-LICENSE.
// Allow small OCR mistakes, not a substring or a partial item name.
const words = (s:string) => s.toLowerCase().match(/[a-z]+/g) ?? []
const spelling = (s:string) => s.toLowerCase().replace(/[^a-z0-9]/g,'').replace(/0/g,'o')

export function distance(a:string,b:string) {
  let prev=Array.from({length:b.length+1},(_,i)=>i)
  for(let i=1;i<=a.length;i++) {
    const row=[i]
    for(let j=1;j<=b.length;j++)
      row.push(Math.min(row[j-1]+1,prev[j]+1,prev[j-1]+Number(a[i-1]!==b[j-1])))
    prev=row
  }
  return prev[b.length]
}

export function nameMatcher(items:Map<string,any[]>) {
  const index=new Map<string,Set<string>>()
  for(const [id,entries] of items) {
    if((entries.length!==1 && !entries.every(e=>e.namespace==='UNIQUE')) || id.length<7 || /[0-9]/.test(id)) continue
    for(const word of words(entries[0].name)) {
      if(word.length<3) continue
      if(!index.has(word)) index.set(word,new Set())
      index.get(word)!.add(id)
    }
  }
  return (line:string) => {
    if(!/^[a-z0 '’.-]{7,65}$/i.test(line)) return
    const list=words(line.replace(/0/g,'o'))
    if(list.length<2 || list.length>7) return
    const query=spelling(line)
    if(query.length<7) return
    const candidates=new Set<string>()
    for(const word of list)
      for(const id of index.get(word)??[]) candidates.add(id)
    if(candidates.size>180) return
    let best='', score=0, runner=0
    for(const id of candidates) {
      if(Math.abs(id.length-query.length)>2) continue
      const entry=items.get(id)![0]
      if(words(entry.name).length!==list.length) continue
      const delta=distance(query,id)
      if(delta>(id.length>=16?2:1)) continue
      const similarity=1-delta/Math.max(id.length,query.length)
      if(similarity>score) {runner=score; score=similarity; best=id}
      else runner=Math.max(runner,similarity)
    }
    if(score>=0.875 && score-runner>=0.055) return items.get(best)![0].name as string
  }
}
