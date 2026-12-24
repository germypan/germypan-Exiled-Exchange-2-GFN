// The engine only receives the processed crop, never the full screen. No OCR requests leave the PC.
import core from '../src/Windows/Generated/package/tesseract-core-simd-lstm.wasm.js'
import english from '../src/Windows/Generated/eng.traineddata'
export type Crop = {width:number,height:number,pixels:string}
type Word = {left:number,top:number,width:number,height:number,text:string,confidence:number}
export async function readCrops(crops:Crop[]) {
  const m = await core({print:()=>{},printErr:()=>{}})
  m.FS.writeFile('/eng.traineddata',english)
  const api = new m.TessBaseAPI()
  if (api.Init('/','eng',m.OEM_LSTM_ONLY)!==0) throw Error('OCR initialization failed')
  api.SetPageSegMode(m.PSM_SINGLE_BLOCK)
  api.SetVariable('user_defined_dpi','200')
  const rows:string[][] = []
  try {
    for(const crop of crops.slice(0,2)) {
      const {width:w,height:h}=crop
      if (w<40||h<40||w*h>6000000) continue
      const bytes=Buffer.from(crop.pixels,'base64')
      if (bytes.length!==w*h) continue
      const ptr=m._malloc(bytes.length)
      try {
        m.HEAPU8.set(bytes,ptr)
        api.SetImage(ptr,w,h,1,w)
        api.Recognize(null)
        const words: Word[] = []
        for (const line of api.GetTSVText(0).split('\n')) {
          const fields=line.split('\t')
          if (fields[0]!=='5'||!fields[11]) continue
          words.push({left:+fields[6],top:+fields[7],width:+fields[8],height:+fields[9],confidence:+fields[10],text:fields[11]})
        }
        const lines:Word[][] = []
        for(const word of words.sort((a,b)=>a.top+a.height/2-b.top-b.height/2)) {
          const line=lines.find(row=>Math.abs(row[0].top+row[0].height/2-word.top-word.height/2)<Math.max(4,word.height*0.52))
          if (line) line.push(word)
          else lines.push([word])
        }
        rows.push(lines.map(row=>row.sort((a,b)=>a.left-b.left).map(w=>w.text).join(' ')))
        api.Clear()
      } finally { m._free(ptr) }
    }
    return rows
  } finally { api.End(); m.destroy(api) }
}
