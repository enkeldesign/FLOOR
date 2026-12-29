// The dashboard editor accepts a single module. Keep its source identical to
// the tested modules apart from this one static import and its named export.
import { readFileSync } from 'node:fs'

const read = path => readFileSync(new URL('../' + path, import.meta.url), 'utf8')
const source = read('worker/voices/index.js')
const catalogue = read('web/wwwroot/moments.js')
const statement = "import { moments } from '../../web/wwwroot/moments.js'"
if (source.split(statement).length !== 2 || catalogue.split('export const moments').length !== 2)
  throw new Error('Review the voice module imports before deploying')
process.stdout.write(source.replace(statement, () => catalogue.replace('export const moments', 'const moments')))
