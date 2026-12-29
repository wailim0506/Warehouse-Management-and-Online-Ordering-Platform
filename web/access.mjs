import { randomBytes } from 'node:crypto'
import { createPool } from 'mysql2/promise'
import bcrypt from 'bcryptjs'

// UIController.DetermineFun defines desktop modules. Split them into narrower web operations.
const roles = new Map([
  ['C',['Products','Favourites','Orders','Feedback']],
  ['MP01',['Orders','Feedback','Stock','Suppliers','Listings','Delivery','Invoices','Reports','Customers','Staff']],
  ['MP02',['Orders','Stock','Suppliers','Invoices','Staff']],
  ['MP03',['Staff']],
  ['MP04',['Delivery','Staff']],
  ['MP05',['Stock','Suppliers','Staff']],
  ['MP06',['Orders','Invoices','Customers','Staff']]
])
const writes = new Map([
  ['C',['order','favourite','feedback','amend','cancel']],
  ['MP01',['product','listing','receive','Supplier','Customer','Staff','advance','cancel','amend','reply']],
  ['MP02',['receive','advance']],
  ['MP03',['Staff']],
  ['MP04',['advance']],
  ['MP05',['receive','Supplier']],
  ['MP06',['advance','amend','cancel','Customer']]
])

export function allowed(user,action) {
  return user.role==='preview' || writes.get(user.role)?.includes(action)
}

export function visible(state,user) {
  const {role,account,uid}=user
  if (role==='preview') return state
  const modules=roles.get(role)
  const has=name=>modules.includes(name)
  state.session={uid,role,modules,actions:writes.get(role)}
  if (role==='C') {
    state.orders=state.orders.filter(o=>o.owner===account)
    state.products=state.products.filter(p=>p.listed).map(({supplier,...p})=>p)
    state.contacts=[]
  } else {
    state.contacts=state.contacts.filter(c=>has(c.kind==='Staff'?'Staff':c.kind+'s'))
    if (!has('Stock') && !has('Listings')) state.products=[]
    if (role==='MP04') state.orders=state.orders.filter(o=>['Ready to ship','Shipped','Delivered'].includes(o.status))
    else if (!has('Orders')) state.orders=[]
  }
  if (!has('Stock')) state.receipts=[]
  const ids=new Set(state.orders.map(o=>o.id))
  state.events=state.events.filter(e=>ids.has(e.orderId))
  state.feedback=state.feedback.filter(f=>has('Feedback') && ids.has(f.orderId))
  for (const o of state.orders) delete o.owner
  return state
}

export function connection(value) {
  if (!value) throw Error('Set WAREHOUSE_CONNECTION_STRING before starting MySQL authentication.')
  const params=new Map()
  for (const field of value.split(';')) {
    if (!field.trim()) continue
    const pos=field.indexOf('=')
    if (pos<1) throw Error('Invalid connection string field.')
    params.set(field.slice(0,pos).trim().toLowerCase().replaceAll(' ',''),field.slice(pos+1).trim())
  }
  const host=params.get('server')||params.get('host')
  const user=params.get('userid')||params.get('uid')||params.get('user')
  const database=params.get('database')
  const password=params.get('password')||params.get('pwd')
  const port=Number(params.get('port')||3306)
  if (!host || !user || !password || !database || !Number.isInteger(port) || port<1 || port>65535)
    throw Error('Check server, port, database, user ID and password settings.')
  const local=['localhost','127.0.0.1','::1'].includes(host)
  const mode=params.get('sslmode')?.toLowerCase()
  const tls=!local || (mode && !['none','disabled'].includes(mode))
  return {host,port,user,database,password,ssl:tls?{rejectUnauthorized:true,verifyIdentity:true}:undefined,
    connectionLimit:4,connectTimeout:5000,multipleStatements:false}
}

export function mysqlIdentity(settings) {
  const db=createPool(settings)
  async function lookup(uid) {
    if (typeof uid!=='string' || !/^LM[CS][a-zA-Z0-9]{1,5}$/.test(uid)) return null
    const customer=uid.startsWith('LMC')
    const [rows]=await db.execute(customer ?
      `SELECT a.customerAccountID AS account,a.Password AS hash,a.Status AS status,'C' AS role,
      c.company AS name,c.warehouseAddress AS address FROM customer_account a
      JOIN customer c ON c.customerID=a.customerID WHERE a.customerID=?` :
      `SELECT a.staffAccountID AS account,a.password AS hash,a.status AS status,p.permissionID AS role
      FROM staff_account a JOIN staff_account_permission p ON p.staffAccountID=a.staffAccountID
      WHERE a.staffID=?`,[uid])
    const row=rows[0]
    if (rows.length!==1 || row.status!=='active' || !roles.has(row.role) || customer!==(row.role==='C')) return null
    return {...row,uid}
  }
  async function history(user) {
    const [rows]=await db.execute(user.role==='C' ?
      'SELECT loginDate FROM customer_login_history WHERE customerAccountID=? ORDER BY loginDate DESC LIMIT 10' :
      'SELECT loginDate FROM staff_login_history WHERE staffAccountID=? ORDER BY loginDate DESC LIMIT 10',[user.account])
    return rows.map(r=>r.loginDate)
  }
  return {lookup,history,close:()=>db.end()}
}

export function sessions(identity) {
  const live=new Map()
  const attempts=[]
  const cookie='warehouse_'+randomBytes(6).toString('hex')
  const key=req=>req.headers.cookie?.split('; ').find(s=>s.startsWith(cookie+'='))?.slice(cookie.length+1)
  const dummy=bcrypt.hashSync(randomBytes(32).toString('hex'),11)
  return {
    async login(req,res,body) {
      const now=Date.now()
      while (attempts.length && attempts[0]<now-60000) attempts.shift()
      if (attempts.length>=12) return false
      attempts.push(now)
      const uid=body?.uid
      const pass=body?.password
      if (typeof pass!=='string' || !pass.length || Buffer.byteLength(pass)>72) return false
      const user=await identity.lookup(uid)
      if (!await bcrypt.compare(pass,user?.hash||dummy) || !user) return false
      live.delete(key(req))
      for (const [token,s] of live) if (s.until<=now) live.delete(token)
      const token=randomBytes(32).toString('hex')
      live.set(token,{...user,until:now+1800000})
      res.setHeader('Set-Cookie',cookie+'='+token+'; Path=/; HttpOnly; SameSite=Strict; Max-Age=1800')
      return true
    },
    async current(req) {
      const token=key(req)
      const saved=live.get(token)
      if (!saved || saved.until<=Date.now()) { live.delete(token); return null }
      const fresh=await identity.lookup(saved.uid)
      if (!fresh || ['hash','role','account'].some(k=>fresh[k]!==saved[k]) || !live.has(token)) {
        live.delete(token)
        return null
      }
      return fresh
    },
    logout(req,res) {
      live.delete(key(req))
      res.setHeader('Set-Cookie',cookie+'=; Path=/; HttpOnly; SameSite=Strict; Max-Age=0')
    }
  }
}
