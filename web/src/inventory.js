import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'

const inventory = {
  queryKey: ['inventory'],
  async queryFn({signal}) {
    const response = await fetch('/api',{signal})
    if (response.status===401) return {signedOut:true}
    if (!response.ok) throw Error('Could not load inventory. Refresh to try again.')
    return response.json()
  },
  staleTime: 15000,
  refetchInterval: query => query.state.data?.session ? 30000 : false,
  retry: 1
}

export function useInventory() {
  return useQuery(inventory)
}

export function useSave(onSaved) {
  const client = useQueryClient()
  return useMutation({
    retry: false,
    async mutationFn({path,body}) {
      const response = await fetch(path,{
        method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body)
      })
      if (response.status===401) window.location.reload()
      if (!response.ok) {
        const problem=await response.json().catch(()=>null)
        throw Error(problem?.error||'Action unavailable. Refresh and check the form.')
      }
    },
    async onSuccess(_, variables) {
      await client.invalidateQueries({queryKey:inventory.queryKey})
      onSaved(variables)
    }
  })
}
