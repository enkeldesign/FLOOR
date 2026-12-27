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
    link.download = 'Solkajen-dag-' + day + '.json'
    link.click()
    setTimeout(() => URL.revokeObjectURL(url), 60_000)
  }

  function preview(data) {
    if (!data) return finish('Filen går inte att läsa. Ditt torn är kvar.')
    pending = JSON.parse(data)
    result.textContent = 'Dag ' + pending.day + ' · ' + pending.floors + ' plan inklusive lobbyn · ' +
      pending.people + ' personer. Vill du byta torn? En kopia av det nuvarande tornet sparas i webbläsaren.'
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
    finish('Ditt torn är kvar.')
    file.focus()
  }
  byId('replace').onclick = () => {
    if (!pending) return
    const ok = adopt(pending.save)
    finish(ok ? 'Tornet är öppet.' : 'Kunde inte byta torn. Kontrollera lagringen och andra flikar.')
    recover.hidden = !backup()
    file.focus()
  }
  recover.onclick = () => preview(player.InspectBackup(backup() || ''))
}
