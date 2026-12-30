import { readFileSync,writeFileSync,mkdirSync,rmSync } from 'node:fs'
import { execFileSync } from 'node:child_process'
import { createHash } from 'node:crypto'
import { resolve,join } from 'node:path'

const folder = resolve('src/Windows/Generated')
mkdirSync(folder,{recursive:true})
const file = join(folder,'tesseract.js-core-6.0.0.tgz')
const model = join(folder,'eng.traineddata')
const rec = join(folder,'en_PP-OCRv4_rec_mobile.onnx')
execFileSync('curl',['-fsSL','--retry','2','https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0/onnx/PP-OCRv4/rec/en_PP-OCRv4_rec_mobile.onnx','-o',rec])
check(rec,'e8770c967605983d1570cdf5352041dfb68fa0c21664f49f47b155abd3e0e318')
function check(path,digest) {
  const data = readFileSync(path)
  if (createHash('sha256').update(data).digest('hex')!==digest) throw Error('Invalid OCR package: '+path)
  return data
}
execFileSync('curl',['-fsSL','--retry','2','https://registry.npmjs.org/tesseract.js-core/-/tesseract.js-core-6.0.0.tgz','-o',file])
check(file,'197b53b6bc42b7270c99b079e438992096d71a2b9b8237c6349491bd22fbd5a0')
execFileSync('tar',['-xzf',file,'-C',folder,'package/tesseract-core-simd-lstm.wasm.js','package/LICENSE'])
execFileSync('curl',['-fsSL','--retry','2','https://raw.githubusercontent.com/tesseract-ocr/tessdata_fast/4.1.0/eng.traineddata','-o',model])
check(model,'7d4322bd2a7749724879683fc3912cb542f19906c83bcc1a52132556427170b2')
writeFileSync(join(folder,'OCR-LICENSE.txt'),'PaddleOCR en_PP-OCRv4_rec_mobile, PaddlePaddle Authors, ONNX via RapidAI/RapidOCR v3.10.0, Apache 2.0\nTesseract.js-core 6.0.0, Tesseract, tessdata_fast 4.1.0 (eng), Apache 2.0\n'+readFileSync(join(folder,'package/LICENSE'),'utf8'))
rmSync(file)
