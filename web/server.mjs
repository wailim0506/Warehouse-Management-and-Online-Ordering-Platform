import { createServer } from 'node:http'
import { existsSync, readFileSync } from 'node:fs'
import { join, resolve } from 'node:path'
import { fileURLToPath } from 'node:url'
import { openStore, InputError, validSku } from './store.mjs'

import { connection, mysqlIdentity, sessions, visible, allowed } from './access.mjs'

const assets = new Map([['/', 'text/html'], ])
export function warehouse(root,identity) {
  if (!identity) throw Error('Specify the MySQL identity service or an explicit preview.')
  const auth=identity==='preview' ? null : sessions(identity)
  const store = openStore(root)
  const server = createServer(async (req,res) => {
    function send(status, type, data) {
      res.writeHead(status, {'Content-Type':type, 'Cache-Control':'no-store',
        'X-Content-Type-Options':'nosniff','Cross-Origin-Resource-Policy':'same-origin',
        'Content-Security-Policy':"default-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'self'"})
      res.end(data)
    }
    const json = (code, data) => send(code,'application/json',JSON.stringify(data))
    const host = '127.0.0.1:' + server.address().port
    const path = req.url
    try {
      if (req.headers.host !== host || (req.headers.origin && req.headers.origin !== 'http://' + host))
        return json(403,{error:'Invalid origin'})
      if (req.method === 'GET') {
        const type = assets.get(path) || (/^\/assets\/[\w-]+\.(css|js)$/.test(path) &&
          (path.endsWith('.js') ? 'text/javascript' : 'text/css'))
        if (type) return send(200,type+'; charset=utf-8',
          readFileSync(new URL('./dist'+(path === '/' ? '/index.html' : path),import.meta.url)))
        const user=auth ? await auth.current(req) : {role:'preview'}
        if (!user) return json(401,{error:'Sign in required.'})
        if (path === '/api') {
          const state = visible(store.snapshot(user),user)
          if (auth) state.session.history=await identity.history(user)
          state.brand.logo = existsSync(join(root,'logo.png'))
          for (const p of state.products) p.photo = existsSync(join(root,'products',p.sku+'.png'))
          return json(200,state)
        }
        if (path === '/logo.png' || (path.startsWith('/products/') && path.endsWith('.png') && validSku(path.slice(10,-4)))) {
          const file = join(root,path)
          if (existsSync(file)) return send(200,'image/png',readFileSync(file))
        }
      }
      if (req.method === 'POST' && ['/products','/orders','/operations','/login','/logout'].includes(path)) {
        if (req.headers.origin !== 'http://' + host || req.headers['content-type'] !== 'application/json')
          return json(403,{error:'Expected local JSON request'})
        let body = ''
        req.setEncoding('utf8')
        for await (const chunk of req) {
          body += chunk
          if (body.length > 65536) return json(413,{error:'Request too large'})
        }
        const data = JSON.parse(body)
        if (auth && path==='/login') {
          if (!await auth.login(req,res,data)) return json(401,{error:'Sign-in failed. Check account details or try again later.'})
          return json(200,{ok:true})
        }
        if (auth && path==='/logout') {
          auth.logout(req,res)
          return json(200,{ok:true})
        }
        const user=auth ? await auth.current(req) : {role:'preview'}
        if (!user) return json(401,{error:'Sign in required.'})
        const action=path==='/products'?'product':path==='/orders'?'order':data?.action==='contact'?data.kind:data?.action
        if (!allowed(user,action)) return json(403,{error:'Permission denied.'})
        if (path === '/products') store.save(data)
        else if (path === '/operations') store.update(data,user)
        else store.order(data,user)
        return json(200,{ok:true})
      }
      json(404,{error:'Not found'})
    } catch (e) {
      if (e instanceof InputError) return json(400,{error:e.message})
      if (e instanceof SyntaxError) return json(400,{error:'Invalid JSON'})
      json(500,{error:'Could not complete request. Check catalog files and storage.'})
    }
  })
  return server.on('close',()=>{store.close(); if (auth) identity.close()})
}

if (import.meta.main) {
  const root = resolve(process.env.WAREHOUSE_CATALOG || fileURLToPath(new URL('../catalog',import.meta.url)))
  const preview=process.argv.includes('--preview')
  if (preview && process.env.WAREHOUSE_CONNECTION_STRING) throw Error('Cannot use preview with MySQL configured.')
  const server = warehouse(root,preview ? 'preview' : mysqlIdentity(connection(process.env.WAREHOUSE_CONNECTION_STRING)))
  server.listen(Number(process.env.PORT || 4178),'127.0.0.1',() =>
    console.log('Warehouse running at http://127.0.0.1:' + server.address().port))
}
