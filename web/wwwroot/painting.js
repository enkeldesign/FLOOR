// Fixed-width commands from Drawing.cs. The managed span is valid for this call only.
const canvas = document.querySelector('#city')
const ctx = canvas.getContext('2d', { alpha: false })
let data = new Float64Array(8192)
let colors = new Map()
const align = ['left', 'center', 'right']

export function sizeCanvas(width, height) {
  const scale = Math.min(devicePixelRatio || 1, 2, Math.sqrt(4_000_000 / (width * height)))
  canvas.width = Math.round(width * scale)
  canvas.height = Math.round(height * scale)
  ctx.setTransform(canvas.width / width, 0, 0, canvas.height / height, 0, 0)
  ctx.textBaseline = 'middle'
  ctx.lineCap = 'round'
}

export function paint(source, labels) {
  const count = source.length
  if (count > data.length) data = new Float64Array(count * 2)
  source.copyTo(data)
  if (colors.size > 4096) colors.clear()
  let label = 0

  for (let i = 0; i < count; i += 8) {
    const x = data[i + 1], y = data[i + 2], w = data[i + 3], h = data[i + 4]
    const rgb = data[i + 5], extra = data[i + 7]
    let color = colors.get(rgb)
    if (!color) {
      color = '#' + rgb.toString(16).padStart(6, '0')
      colors.set(rgb, color)
    }
    ctx.globalAlpha = data[i + 6]
    switch (data[i]) {
      case 0:
        ctx.fillStyle = color
        if (extra > 0) {
          ctx.beginPath()
          ctx.roundRect(x, y, w, h, extra)
          ctx.fill()
        } else {
          ctx.fillRect(x, y, w, h)
        }
        break
      case 1:
        ctx.fillStyle = color
        ctx.beginPath()
        ctx.ellipse(x + w / 2, y + h / 2, w / 2, h / 2, 0, 0, Math.PI * 2)
        ctx.fill()
        break
      case 2:
        ctx.strokeStyle = color
        ctx.lineWidth = extra
        ctx.beginPath()
        ctx.moveTo(x, y)
        ctx.lineTo(w, h)
        ctx.stroke()
        break
      case 3:
        ctx.fillStyle = color
        ctx.font = (extra ? '700 ' : '400 ') + w + 'px Arial, "Liberation Sans", "DejaVu Sans", sans-serif'
        ctx.textAlign = align[h + 1]
        ctx.fillText(labels[label++], x, y)
        break
    }
  }
}
