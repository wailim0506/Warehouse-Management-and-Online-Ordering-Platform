import { useState } from 'react'

async function request(path,body) {
  const result=await fetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)})
  if (!result.ok) throw Error(result.status===401?'Sign-in failed. Check your details or try later.':'Account service unavailable.')
  window.location.reload()
}

export function SignIn() {
  const [message,setMessage]=useState('')
  const [pending,setPending]=useState(false)
  async function login(e) {
    e.preventDefault()
    setPending(true)
    try { await request('/login',Object.fromEntries(new FormData(e.currentTarget))) }
    catch (err) { setMessage(err.message); setPending(false) }
  }
  return <main className="signin">
    <form onSubmit={login}>
      <small>Warehouse</small><h1>Sign in</h1>
      <p>Use your existing customer or staff account.</p>
      <label>User ID<input required name="uid" autoComplete="username" maxLength={8}/></label>
      <label>Password<input required type="password" name="password" autoComplete="current-password"/></label>
      <p role="alert">{message}</p>
      <button className="primary" disabled={pending}>Sign in</button>
    </form>
  </main>
}

export function Account({session}) {
  const [error,setError]=useState('')
  return <article>
    <h2>{session.uid}</h2>
    <p>Permission group · {session.role}</p>
    <h3>Recent desktop sign-ins</h3>
    {session.history.length===0 && <p>No recorded sign-ins.</p>}
    {session.history.map(time=><small key={time}>{new Date(time).toLocaleString()}</small>)}
    <p role="alert">{error}</p>
    <button onClick={()=>request('/logout',{}).catch(e=>setError(e.message))}>Sign out</button>
  </article>
}
