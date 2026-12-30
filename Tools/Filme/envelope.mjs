import { readFile, writeFile, rename } from 'node:fs/promises'
import { randomBytes, createCipheriv, publicEncrypt, constants } from 'node:crypto'
export async function prepare(folder, id, links) {
  if (!['som', 'vozes'].includes(folder) || !/^[a-f0-9]{32}$/.test(id)) throw Error('Invalid request')
  const base = new URL('../../Art/Filme/' + folder + '/' + id,import.meta.url).href
  const pub = await readFile(new URL(base+'.pub'), 'utf8')
  const secret = randomBytes(32), nonce = randomBytes(12)
  const cipher = createCipheriv('aes-256-gcm',secret,nonce)
  const data = Buffer.concat([cipher.update(links.map(x=>JSON.stringify(x)).join('\n'),'utf8'),cipher.final()])
  const key = publicEncrypt({key:pub,padding:constants.RSA_PKCS1_OAEP_PADDING,oaepHash:'sha256'},secret)
  const envelope = {payload:data.toString('base64'), iv:nonce.toString('base64'), tag:cipher.getAuthTag().toString('base64'), key:key.toString('base64')}
  await writeFile(new URL(base+'.part'),JSON.stringify(envelope),{flag:'wx'})
  await rename(new URL(base+'.part'),new URL(base+'.envelope'))
}
