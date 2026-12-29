export function transfer(player, backup, adopt) {
  const byId = id => document.getElementById(id)
  const file = byId('import')
  const result = byId('file-result')
  const actions = byId('adopt')
  const recover = byId('recover')
  const keep = byId('keep')
  let pending = null, serial = 0
  recover.hidden = !backup()

  function finish(message) {
    serial++
    file.value = ''
    pending = null
    actions.hidden = true
    result.textContent = message
  }

  byId('export').onclick = () => {
    const data = player.ExportFile()
    const { day } = JSON.parse(data)
    const url = URL.createObjectURL(new Blob([data], { type: 'application/json' }))
    const link = document.createElement('a')
    link.href = url
    link.download = player.TowerName().replace(/[\\/:*?"<>|]/g, '-') + '-day-' + day + '.json'
    link.click()
    setTimeout(() => URL.revokeObjectURL(url), 60_000)
  }

  function preview(data) {
    if (!data) return finish('Cannot read this file. Your tower is safe.')
    pending = JSON.parse(data)
    result.textContent = 'Day ' + pending.day + ' · ' + pending.floors + ' floors including the lobby · ' +
      pending.people + ' people. Switch towers? The browser will keep a backup of your current tower.'
    actions.hidden = false
    keep.focus()
  }
  file.onchange = async () => {
    const selected = file.files[0]
    finish('')
    const id = serial
    if (!selected) return
    if (selected.size > 90112) return preview('')
    try {
      const data = await selected.text()
      if (id === serial) preview(player.InspectFile(data))
    } catch { if (id === serial) preview('') }
  }
  keep.onclick = () => {
    finish('You kept your tower.')
    file.focus()
  }
  byId('replace').onclick = () => {
    if (!pending) return
    const ok = adopt(pending.save)
    finish(ok ? 'Tower opened.' : 'Could not switch towers. Check browser storage and other tabs.')
    recover.hidden = !backup()
    file.focus()
  }
  recover.onclick = () => preview(player.InspectBackup(backup() || ''))
  return () => {
    finish('')
    recover.hidden = !backup()
  }
}
