// The quay is drawn on a small, whole-pixel grid. Its origin is the centre of
// the lobby threshold. Keep the floor buttons in HTML on the same 36px grid.
export const step = 36
const ink = '#261e39', shadow = '#49304a', wood = '#975357', oak = '#d68765', brass = '#ffc074'
const lemon = '#fff1ab', white = '#fff5db', red = '#d95851', leaf = '#39736a'
const { round, floor, sin, cos, PI, max, min } = Math
const looks = [
  ['#ffd0a1','#7f3838','#eb544c','#ffbe57',0], ['#b86848','#302039','#409cb1','#a3e8cc',1],
  ['#ffd29a','#432742','#ffb22f','#fff2c0',2], ['#ed9a65','#40203b','#cd5b98','#ffc8a3',3],
  ['#f5b689','#d7c8b7','#377b70','#c1db71',1], ['#a95545','#372037','#9475cd','#ffb24e',3],
  ['#ffcc9b','#d06537','#468fa9','#fff1ad',2], ['#f4af8b','#372038','#ba526d','#fda788',0],
  ['#f5ae81','#8e3730','#378084','#d8fa8a',1], ['#be7149','#372333','#c56b39','#f9d5bd',2]
]
function brush(c) {
  function box(x,y,w,h,colour) {
    c.fillStyle = colour
    c.fillRect(round(x), round(y), round(w), round(h))
  }
  function line(x,y,endX,endY,colour) {
    const length = max(1, round(max(Math.abs(endX-x), Math.abs(endY-y))))
    for (let i=0; i<=length; i++) box(x+(endX-x)*i/length, y+(endY-y)*i/length, 1,1,colour)
  }
  function oval(x,y,rx,ry,colour) {
    for(let i=-ry; i<=ry; i++) {
      const r=round(rx * Math.sqrt(1 - i*i / ((ry+.25)*(ry+.25))))
      box(x-r,y+i,2*r+1,1,colour)
    }
  }
  function gleam(x,y,r,colour) {
    const light=c.createRadialGradient(x,y,0,x,y,r)
    light.addColorStop(0,colour)
    light.addColorStop(1,'#ffb14200')
    box(x-r,y-r,r*2,r*2,light)
  }
  function star(x,y,colour,r=1) {
    box(x-r,y,r*2+1,1,colour)
    box(x,y-r,1,2*r+1,colour)
  }
  function person(id,x,y,beat=0,walk=false,wave=false) {
    const [skin,hair,coat,trim,style]=looks[id]
    const stride=walk ? round(2*sin(beat*12)) : 0
    const bob=walk ? Math.abs(stride)-1 : (sin(beat*2+id)>.65 ? 1 : 0)
    box(x-3-stride,y-5,3,5,ink); box(x+1+stride,y-5,3,5,ink)
    box(x-3-stride,y-1,2,1,trim); box(x+1+stride,y-1,2,1,trim)
    y-=bob
    box(x-4,y-10,9,7,ink); box(x-3,y-10,7,6,coat); box(x-2,y-8,1,4,trim)
    box(x-5,y-9,2,4,coat); box(x-5,y-6,2,2,skin)
    const arm=wave ? 4+round(sin(beat*7)) : 0
    box(x+4,y-9-arm,2,4+min(2,arm),coat); box(x+5,y-6-arm*2,2,2,skin)
    if(wave) box(x+5,y-13,1,4,coat)
    box(x-3,y-10,7,2,trim)
    box(x-4,y-18,9,9,ink); box(x-5,y-17,11,7,ink); box(x-3,y-19,7,2,ink)
    box(x-4,y-16,9,6,skin); box(x-5,y-14,1,2,skin)
    box(x-2,y-14,1,2,ink); box(x+2,y-14,1,2,ink)
    box(x-4,y-12,2,1,'#d66c59'); box(x+3,y-12,2,1,'#d66c59')
    box(x,y-11,1,1,'#9b4540')
    box(x-4,y-17,9,2,hair); box(x-3,y-18,7,1,hair); box(x-4,y-16,2,2,hair)
    if(style===0 || style===3) {
      box(x-5,y-16,2,6,hair); box(x+4,y-16,2,6,hair); box(x-5,y-12,1,3,hair)
      box(x-2,y-16,2,2,hair); box(x+3,y-16,2,2,hair)
      box(x-5,y-17,3,2,trim); box(x-4,y-18,1,4,trim)
      if(style===3) oval(x+2,y-19,3,2,hair)
    } else if(style===1) {
      box(x-4,y-18,3,2,hair); box(x+2,y-18,3,2,hair)
      box(x-2,y-16,3,2,hair); box(x+2,y-16,3,1,hair)
      if (id===4) { box(x-3,y-11,7,2,hair); box(x-1,y-11,3,1,skin) }
    } else {
      box(x-4,y-19,9,3,coat); box(x-3,y-20,7,2,coat); box(x-5,y-17,11,2,trim)
      box(x-1,y-22,3,3,trim)
    }
    if(id===1 || id===4) {
      for(const i of [-4,1]) {
        box(x+i,y-15,4,4,ink); box(x+i+1,y-14,2,2,'#803e41'); box(x+i+1,y-14,1,1,white)
      }
      box(x,y-14,1,1,ink)
    }
  }
  return {box,line,oval,gleam,star,person}
}

export function portrait(canvas,id) {
  const c=canvas.getContext('2d')
  c.clearRect(0,0,18,18)
  brush(c).person(id,8,22)
}

function palette(a,b,q) {
  return 'rgb('+[16,8,0].map(i=>round(((a>>i)&255)*(1-q)+((b>>i)&255)*q)).join(',')+')'
}
function harbour(c, g, q) {
  const {box,oval,line,gleam,star}=brush(c)
  let seed=381
  const rand = n => { seed=(seed*16807)%2147483647; return floor(seed*n/2147483647) }
  const {left,right,top,bottom}=g
  const horizon=-46, width=right-left
  const mix=(a,b)=>palette(a,b,q)
  function gradient(y,end,colours) {
    const fill=c.createLinearGradient(0,y,0,end)
    for(const [stop,day,night] of colours) fill.addColorStop(stop,mix(day,night))
    box(left,y,width,end-y,fill)
  }
  gradient(top,horizon,[[0,0x292340,0x100f27],[.26,0x634574,0x232351],[.55,0xd66a7a,0x424276],
    [.76,0xff9a6e,0x635284],[1,0xffd686,0xba7392]])
  for(let i=0; i<width*.44; i++) {
    const x=left+rand(width), y=top+rand(horizon-top-30)
    c.globalAlpha=(.22+rand(75)/100)*min(1,(horizon-y)/130+q)
    if(i%11===0) star(x,y,lemon,i%3 ? 1 : 2)
    else box(x,y,1,1,white)
  }
  c.globalAlpha=1
  const sx=-min(159,round(-left*.81)), sy=-155+round(126*q)
  gleam(sx,sy,60,'#ffab40be'); oval(sx,sy,18,18,'#fff5b3')
  for(let i=0; i<5; i++) box(sx-20,sy+6+i*3,40,1,'#ffac72bb')
  if(q>.25) {
    c.globalAlpha=min(1,(q-.25)*2)
    const x=min(135,right-27), y=round(-129-q*72)
    gleam(x,y,32,'#d6ecff7a'); oval(x,y,12,12,white)
    oval(x-5,y-4,10,10,mix(0x995774,0x2d305d))
    c.globalAlpha=1
  }
  // Narrow banks of warm light at the lower edges of the clouds.
  for(let i=0;i<width/23;i++) {
    const x=left+rand(width), y=-74-rand(max(80,-top-120)), w=20+rand(57)
    const colour=mix(0xbb6077,0x373367)
    c.globalAlpha=.5
    box(x,y,w,2,colour); box(x+8,y-3,w-15,4,colour)
    box(x+11,y-6,w/2,4,colour); box(x+14,y-8,w/4,2,colour)
    box(x+2,y+2,w*.63,1,mix(0xffc680,0xa37ba4))
    c.globalAlpha=1
  }
  for(let layer=0;layer<3;layer++) {
    const y=horizon-14+layer*7
    const colour=[mix(0xc97473,0x504574),mix(0x9b5766,0x393764),mix(0x663f59,0x272846)][layer]
    for(let x=left;x<right;) {
      const w=10+rand(16), h=9+rand(30-layer*6)
      const roof=y-h
      box(x,roof,w,h,colour)
      if(rand(3)>0) {
        for(let i=0;i<6;i++) box(x+i,roof-i,w-2*i,1,colour)
        box(x+w-4,roof-8,2,8,colour)
      }
      if(layer===2) {
        box(x+2,roof+2,w-4,h-2,'#e3a16823')
        for(let j=roof+3;j<y-3;j+=6) for(let k=x+3;k<x+w-3;k+=5) {
          box(k,j,2,3,rand(6)<2+q*3 ? (rand(3)?brass:lemon) : ink)
        }
      }
      x+=w+rand(4)
    }
  }
  // The old ferry clock and its copper spire.
  const tx=min(137,right-15)
  box(tx-8,-101,17,55,'#493658'); box(tx-6,-99,11,52,'#824862')
  for(let j=0;j<20;j++) box(tx-10+j/2,-102-j,21-j,1,'#392c50')
  box(tx,-133,1,14,ink); star(tx,-132,lemon,1)
  box(tx-10,-102,21,2,ink); box(tx-9,-84,19,2,shadow)
  oval(tx,-92,5,5,lemon); line(tx,-92,tx,-96,shadow); line(tx,-92,tx+3,-90,shadow)
  for(let i=0;i<3;i++) box(tx-5+i*4,-80,2,6,brass)
  gradient(horizon,bottom,[[0,0x9b6175,0x514774],[.33,0x704968,0x272e58],[1,0x292741,0x171831]])
  for(let i=0;i<width*.95;i++){
    const x=left+rand(width), y=horizon+rand(bottom-horizon)
    box(x,y,rand(8)+2,1,rand(3) ? '#f796a23b' : '#31244155')
  }
  for(let i=0;i<width/30;i++) {
    const x=left+rand(width)
    for(let j=0;j<9;j++) box(x+rand(6)-3,horizon+rand(25),1+rand(6),1,'#ffbb6fa3')
  }
  for(const sign of [-1,1]) {
    const x=sign*min(181, (sign===1 ? right : -left)-5)
    box(x-2,-48,5,49,ink)
    for(let j=0;j<19;j++) {
      const cx=x+rand(36)-16,cy=-38-rand(35),r=7+rand(10)
      oval(cx,cy,r,r,ink); oval(cx,cy-3,r-1,r-2,rand(2)?'#293852':'#314052')
      box(cx-5,cy-r-2,6,1,'#765065')
    }
    const lamp=sign*min(128, (sign===1 ? right : -left)-19)
    box(lamp-1,-31,3,32,ink); box(lamp-3,-5,7,6,ink)
    box(lamp-5,-40,11,12,ink); box(lamp-3,-39,7,9,brass)
    box(lamp-2,-38,5,7,lemon); box(lamp-6,-41,13,2,ink); box(lamp-3,-43,7,2,ink)
    gleam(lamp,-34,19,'#ffb2507a')
  }
  for(let x=left;x<right;x+=17) {
    box(x,-13,2,14,ink); box(x,-14,2,1,oak)
  }
  box(left,-11,width,1,ink); box(left,-5,width,1,ink)
  box(left,0,width,12,'#825162')
  for(let x=left;x<right;x+=11) {
    box(x,0,10,10,rand(2)?'#a7615d':'#97565d')
    box(x,1,10,1,oak); box(x+3,4+rand(5),6,1,'#703b5166')
  }
  box(left,10,width,2,'#5d394e'); box(left,12,width,3,ink)
  for(let x=left;x<right;x+=19) box(x,14,5,6,ink)
}

const letters = {
  S:[7,4,7,1,7],O:[7,5,5,5,7],L:[4,4,4,4,7],K:[5,5,6,5,5],
  A:[2,5,7,5,5],J:[1,1,1,5,7],E:[7,4,6,4,7],N:[9,13,15,11,9],
  C:[7,4,4,4,7],F:[7,4,6,4,4],P:[7,5,7,4,4],H:[5,5,7,5,5]
}
function building(c, state, q) {
  const {box,oval,line,gleam,star}=brush(c)
  function sign(word,x,y,colour) {
    for(const letter of word){
      const size=letter==='N'?4:3
      letters[letter].forEach((bits,j)=>{
        for(let i=0;i<size;i++) if(bits & 1<<(size-i-1)) box(x+i,y+j,1,1,colour)
      })
      x+=size+1
    }
  }
  function plant(x,y,h,flowers=false) {
    box(x-3,y-5,6,5,wood); box(x-4,y-5,8,2,oak); box(x-2,y-3,3,3,'#b56351')
    box(x,y-h,1,h-5,'#305753')
    for(let i=0;i<(h-6)/2;i++) {
      const dir=i%2 ? 1 : -1, yy=y-6-i*2
      box(x+(dir===1 ? 1:-4),yy-2,4,3,i%3 ? leaf:'#5b9864')
      box(x+dir*4,yy-3,2,2,i%3 ? '#73a55e':'#acbf67')
      if(flowers && i%3!==0) star(x+dir*4,yy-3,i%2 ? '#f7797e' : brass)
    }
  }
  function lamp(x,y) {
    box(x,y-20,1,20,shadow); box(x-3,y-1,7,3,oak)
    box(x-5,y+1,11,3,brass); box(x-4,y+4,9,1,lemon)
    box(x-1,y+4,3,2,white); gleam(x,y+5,10,'#ffc45066')
  }
  function windowPane(x,y,w,h,curtains) {
    box(x-2,y-2,w+4,h+4,shadow)
    box(x-1,y-1,w+2,h+2,'#d58b7a')
    box(x,y,w,h,palette(0x98658a,0x29315b,q))
    box(x,y+h/3,w,h*.7,palette(0xe28882,0x4e4573,q))
    box(x,y+h*.7,w,h*.3,palette(0xffc28a,0x71547b,q))
    for(let i=0;i<w;i+=4) box(x+i,y+h-2-(i*7%5),3,3+(i*7%5),'#56395199')
    box(x+w/2,y,1,h,wood); box(x,y+4,w,1,wood)
    box(x-3,y+h,w+6,2,oak)
    if(curtains){
      for(const i of [x-2,x+w-2]) {
        box(i-1,y-2,5,h+2,'#af4b51')
        box(i,y-1,2,h+1,'#ed7964')
        box(i-1,y+h/2+2,5,1,brass)
      }
    }
  }
  function table(x,y,w) {
    box(x+1,y-8,2,8,shadow); box(x+w-4,y-8,2,8,shadow)
    box(x,y-9,w,3,wood); box(x,y-9,w,1,brass)
  }
  function shelf(x,y,h) {
    box(x,y-h,13,h,shadow)
    for(let j=0;j<h-4;j+=7) {
      box(x,y-j-2,13,2,wood)
      for(let i=1;i<12;i+=2) box(x+i,y-j-6,2,4,[oak,leaf,red,brass,'#638dab'][(i+j)%5])
    }
    box(x-1,y-h,15,1,oak)
  }
  function sofa(x,y,tone,light) {
    box(x+1,y-4,24,4,shadow)
    box(x,y-11,26,9,tone); box(x+1,y-12,24,2,light)
    box(x+4,y-6,18,1,light); box(x+4,y-5,18,1,shadow)
    for(let i of [x-1,x+23]) { box(i,y-8,4,7,tone); box(i,y-8,4,2,light) }
    box(x+5,y-10,6,4,lemon); box(x+16,y-10,5,4,brass)
  }
  function room(x,y,f,right) {
    c.save()
    c.translate(x,y)
    c.beginPath(); c.rect(0,-32,58,32); c.clip()
    const kind = [['entry','desk'],['flat','cafe'],['shop','office'],['garden','flat'],['office','flat'],['flat','garden']][f][right]
    const lit=state.lit.some(p=>p.to===f)
    const walls=['#ce8967','#cc8264','#b88577','#bb7c66','#b17c6d','#ca916b']
    box(0,-32,58,32,walls[f])
    for(let i=2;i<58;i+=7) box(i,-32,1,24,'#6534591e')
    box(0,-32,58,3,'#793e4b85'); box(0,-10,58,10,wood); box(0,-11,58,1,brass)
    box(0,-4,58,4,oak); box(0,-4,58,1,'#683343')
    if(kind==='garden') {
      windowPane(2,-28,53,22,false)
      for(let i of [11,20,37,46]) box(i,-28,1,22,wood)
      for(let i=0;i<4;i++) {
        const pos=i*14+7
        box(pos,-32,1,9,shadow)
        oval(pos,-24,4,3,'#36655b')
        for(let j=0;j<4;j++) box(pos-4+j*2,-25,2,3+(i+j*3)%8, j%2 ? '#548b64':'#8baa62')
      }
      for(let i=0;i<5;i++) plant(5+i*12,-1,12+(i*7+right*8)%13,i%2===0)
      box(14,-4,28,2,wood); box(15,-7,26,3,'#c37452')
    } else if(kind==='flat') {
      const wx=f===4||f===1 ? 20 : 6
      windowPane(wx,-25,22,16,true)
      shelf(wx>10?3:42,-2,21)
      plant(wx>10?51:36,-2,16,f===5)
      const colours=[['#b3364b','#f46550'],['#226769','#4eb0a0'],['#93445f','#ee8792']]
      sofa(wx-2,-1,...colours[f%3])
      lamp(wx>10?47:33,-27)
      box(wx+3,-2,27,2,'#d06052')
    } else if(kind==='office') {
      windowPane(4,-25,29,14,false)
      box(39,-24,14,10,shadow); box(40,-23,12,8,white)
      for(let i=0;i<4;i++) box(41+i*3,-17-i,2,i+1,i<2?red:leaf)
      table(6,-1,38)
      for(const i of [10,29]) {
        box(i+4,-13,2,4,shadow); box(i,-20,11,8,ink)
        box(i+1,-19,9,6,'#7fc2c0'); box(i+2,-18,5,1,white); box(i+2,-16,3,1,white)
        box(i+4,-7,8,5,leaf); box(i+7,-2,2,2,ink)
      }
      plant(51,-2,14)
    } else if(kind==='cafe') {
      box(2,-29,54,18,wood)
      box(5,-26,21,11,'#385157'); sign('CAFE',8,-23,white)
      for(let j of [-22,-15]){
        box(30,j,24,2,shadow)
        for(let i=0;i<4;i++) box(31+i*6,j-4,4,4,i%2 ? lemon : oak)
      }
      box(23,-10,34,10,'#9b4a40'); box(22,-11,36,2,brass)
      for(let i=0;i<5;i++) {
        box(26+i*6,-8,2,7,wood)
        oval(27+i*6,-13,2,1,'#ffc374')
      }
      table(3,-1,15); lamp(12,-29)
      box(9,-13,4,3,white); box(13,-13,1,2,white)
    } else if(kind==='shop') {
      box(2,-28,54,19,shadow)
      for(let j=0;j<3;j++) {
        box(2,-23+j*6,54,1,oak)
        for(let i=0;i<12;i++) box(4+i*4,-27+j*6,3,4,[leaf,oak,red,'#edaf54','#8eba7e'][(i*3+j)%5])
      }
      for(let i=0;i<3;i++) {
        box(i*17+2,-8,16,8,wood); box(i*17+3,-6,14,2,oak)
        for(let j=0;j<5;j++) oval(i*17+4+j*3,-9-j%2,1,1,[red,'#abc65e',brass][i])
      }
      for(let i=0;i<10;i++) box(i*6,-32,6,6+i%2,i%2?white:'#bc504e')
    } else if(kind==='entry'){
      windowPane(11,-27,28,26,false)
      box(24,-28,3,28,wood); box(21,-12,8,1,brass)
      plant(5,-2,20); plant(49,-2,16,true)
      box(8,-2,33,2,'#ae3443')
    } else {
      box(7,-26,41,11,wood); box(8,-25,39,9,ink)
      sign('SOLKAJEN',11,-23,lemon)
      box(4,-10,36,10,wood); box(6,-7,32,5,oak); box(3,-11,38,2,brass)
      box(10,-14,5,3,brass); box(11,-15,3,1,lemon)
      plant(50,-1,21,true)
    }
    if(!lit) box(0,-32,58,32,'#2520444d')
    else {
      box(0,-32,58,32,'#ffb32a29')
      gleam(30,-23,34,'#ffdc6675')
    }
    c.restore()
  }

  box(-80,-218,160,220,ink)
  box(-78,-217,156,217,wood)
  box(-16,-217,32,217,'#372940')
  for(let i of [-14,-11,-6,5,10,13]) box(i,-216,1,216,'#75506a')
  for(let i=0;i<6;i++) {
    const y=-step*i
    box(-15,y-2,30,2,ink)
    for(let j=0;j<4;j++) box(-3,y-6-j*9,6,1,'#584059')
    for(let side of [0,1]) {
      const x=side ? 18 : -76
      room(x,y-2,i,side)
      box(x-2,y-35,2,35,'#623449'); box(x-2,y-35,1,34,oak)
      box(x+58,y-35,2,35,'#623449'); box(x+58,y-35,1,34,brass)
      box(x-4,y-2,66,4,ink); box(x-3,y-2,64,1,oak); box(x-3,y-1,64,1,wood)
      box(x-3,y-35,63,2,'#42233875')
      box(x+59,y-24,1,9,wood)
    }
  }
  box(-84,-220,168,5,ink); box(-84,-220,168,2,oak); box(-83,-220,166,1,brass)
  box(-82,0,164,3,ink); box(-81,0,162,1,oak)
  // Roof deck with a hand-painted sign and a greenhouse.
  for(let i=-78;i<=78;i+=6) box(i,-230,1,11,ink)
  box(-78,-230,157,1,ink); box(-78,-229,157,1,oak)
  box(28,-233,33,13,shadow); box(29,-232,31,11,'#69617a')
  for(let i=0;i<9;i++) box(27+i,-233-i,35-i*2,1,'#916074')
  for(let i=0;i<5;i++) {
    const x=28+8*i
    box(x,-233,1,13,oak); line(x,-233,x+8-i*4,-241,brass)
    if(i<4) plant(x+4,-220,10+i%2*4)
  }
  box(34,-241,21,1,brass)
  plant(69,-220,15,true)
  for(let i=0;i<4;i++) plant(-73+i*12,-220,14+round(4*cos(i)),true)
  box(-55,-250,1,30,ink); box(-56,-250,1,29,oak); box(-56,-251,3,2,brass)
  box(-24,-238,48,18,ink); box(-23,-237,46,16,wood)
  box(-22,-236,44,13,ink); box(-22,-235,44,1,brass); box(-22,-225,44,1,brass)
  sign('SOLKAJEN',-16,-232,lemon)
  for(let i=-75;i<=75;i+=5) {
    const y=-222-round(3*cos(i*.13))
    if(Math.abs(i)>24) { box(i,y,2,2,i%2?lemon:'#f88269'); gleam(i,y,4,'#ffb35588') }
  }
}

function ferry(p,x,y,t,home) {
  const {box,gleam,star,line}=p
  for(let i=0;i<8;i++) box(x-28-i*3,y+1+round(sin(t*3+i)),8,1,'#ffd7af99')
  box(x-30,y-5,60,6,ink); box(x-28,y-3,56,2,red)
  for(let i=0;i<4;i++) box(x+30-i,y-5+i,4,1,ink)
  box(x-28,y-7,62,2,white); box(x-25,y-15,48,8,'#de9d79')
  box(x-26,y-16,50,2,white)
  for(let i=0;i<9;i++) box(x-23+i*5,y-13,3,4,home && i%3!==0 ? lemon : shadow)
  box(x-18,y-23,6,7,red); box(x-18,y-23,6,2,ink)
  box(x+4,y-22,15,6,white); box(x+3,y-23,17,1,ink)
  for(let i=0;i<3;i++) box(x+5+i*5,y-21,3,4,'#54516c')
  box(x-2,y-31,1,15,ink); box(x-10,y-30,8,4,red)
  line(x-1,y-29,x+9,y-23,shadow)
  if(home) {
    gleam(x,y-10,23,'#ffc75e99')
    for(let i=0;i<6;i++) star(x-22+i*9,y-8,lemon)
    const lift=round(2*cos(t*3))
    box(x+26,y-17,5,6,leaf); box(x+26,y-21,5,4,'#ffb176')
    box(x+26,y-22,5,2,ink); box(x+30,y-18,3,2,leaf); box(x+32,y-19+lift,2,2,lemon)
    ;['0110110','1111111','1111111','0111110','0011100','0001000'].forEach((row,j)=>{
      for(let i=0;i<7;i++) if(row[i]==='1') box(x+25+i,y-32+j+lift,1,1,'#ff6d74')
    })
  }
}

// Cache the expensive scenery separately. Only the small sprites, the lift,
// water, flag and sparks are repainted on a running frame.
export function makePainter(canvas, backdrop) {
  const c=canvas.getContext('2d',{alpha:false}), base=backdrop.getContext('2d',{alpha:false})
  const p=brush(c)
  let last
  return function paint(g,state,seconds,travel,arrived,quiet) {
    const {w,h,x,y}=g
    const key=[w,h,x,y,...state.lit.map(r=>r.to)].join('/')
    const done=state.lit.length===state.total
    const t=quiet ? 0 : seconds
    if(key!==last){
      if(canvas.width!==w || canvas.height!==h) {
        canvas.width=backdrop.width=w
        canvas.height=backdrop.height=h
      }
      base.setTransform(1,0,0,1,x,y)
      const q=state.lit.length/state.total
      harbour(base,{left:-x,right:w-x,top:-y,bottom:h-y},q)
      building(base,state,q)
      last=key
    }
    c.setTransform(1,0,0,1,0,0); c.drawImage(backdrop,0,0)
    c.translate(x,y)
    const {box,oval,gleam,person,star,line}=p
    const car=travel ? state.floor+(travel.to-state.floor)*travel.t : state.floor
    const cy=-round(car*step)
    const light=quiet ? 1 : min(1,arrived*3)
    for(let i=0;i<14;i++){
      const high=round(sin(t*3+i*.3))
      box(-54+i,-249+high,1,9,'#285a97'); box(-54+i,-246+high,1,2,brass)
      if(i===4||i===5) box(-54+i,-249+high,1,9,brass)
    }
    // A gull glides behind the roof.
    for(let i=0;i<3;i++){
      const a=round((t*6+i*11+23)%(w+50))-x-24, b=-244-i*4-round(5*cos(t+i))
      if(a>-81&&a<81) continue
      const high=round(1+sin(t*3+i))
      line(a-3,b-high,a,b,white);line(a,b,a+3,b-high,white)
    }
    for(let i=0;i<10;i++) {
      const px=round(-x+(i*137+56)%w), py=round(-y+9+(i*73)%max(16,y-240))
      if(sin(t*1.7+i)>.5 && py<-239) star(px,py,white)
    }
    // Neighbours at work, and Miso waiting by the front door.
    for(let i=0;i<5;i++){
      const dx=round((i%2 ? -1 : 1)*(54+9*sin(t*.44+i)))
      const dy=-step*(i+1)-3
      if(!state.lit.some(r=>r.to===i+1 && Math.sign(dx)===signOf(r))) {
        c.save(); c.translate(dx,dy); c.scale(.75,.75)
        person(6+i%4,0,0,t,!quiet&&Math.abs(cos(t*.44+i))>.45); c.restore()
      }
    }
    const cat=-65+round(3*sin(t*.59))
    box(cat-4,-8,8,5,'#ff9348'); box(cat+1,-12,6,7,oak)
    box(cat+1,-13,2,2,brass); box(cat+5,-13,2,2,brass)
    box(cat+2,-10,1,1,ink); box(cat+5,-10,1,1,ink)
    box(cat+1,-7,4,3,lemon); line(cat-4,-6,cat-7,-9-round(2*cos(t*3)),brass)
    const seen=new Set()
    function signOf(r){return state.lit.find(v=>v.to===r.to)===r ? 1 : -1}
    for(const r of state.lit){
      const side=signOf(r), a=-r.to*step-3, lx=side*66
      const fresh=r.to===state.floor && !travel
      const run=fresh ? light : 1
      person(r.id,side*(9+round(30*run)),a,t,run<1,done)
      box(lx-1,a-31,2,8,shadow)
      oval(lx,a-20,5,6,'#ef6140'); oval(lx,a-20,4,5,'#ffbe48'); oval(lx,a-20,2,5,lemon)
      box(lx-3,a-26,7,1,shadow); box(lx-3,a-14,7,1,shadow); box(lx,a-13,1,3,brass)
      gleam(lx,a-20,19+round(sin(t*3+r.id)),'#ffd655a6')
      if(fresh && !quiet && arrived<1.35) {
        for(let i=0;i<12;i++){
          const dx=round(cos(i*2.4)*arrived*18), dy=round(sin(i*2.4)*arrived*14-6*arrived)
          star(lx+dx,a-18+dy,i%3 ? lemon:white,arrived<.72?1:0)
        }
      }
    }
    for(const r of state.waiting) {
      const dy=-r.from*step
      const nx=seen.has(r.from) ? -50:-30
      seen.add(r.from)
      person(r.id,nx,dy-3,t,false, sin(t*1.7+r.id)>.76)
      box(nx+4,dy-11,4,6,brass); box(nx+5,dy-10,2,4,lemon)
      box(nx-2,dy-31,5,3,lemon); box(nx-1,dy-28,3,1,lemon); box(nx,dy-27,1,1,lemon)
    }
    // The brass car crosses the floor slabs, its passengers stay inside.
    box(-16,cy-35,32,35,ink); box(-15,cy-34,30,32,brass)
    box(-13,cy-32,26,28,wood); box(-12,cy-31,24,26,'#694054')
    box(-11,cy-29,22,22,'#946060')
    box(-11,cy-29,22,9,'#bc7a68')
    box(-6,cy-32,12,2,lemon); gleam(0,cy-29,13,'#ffdf7380')
    box(-14,cy-3,28,1,lemon)
    state.riders.forEach((r,i)=>{
      const dx=state.riders.length===1 ? 0 : (i ? 6:-6)
      person(r.id,dx,cy-5,t)
    })
    if(travel) {
      const k=round(12*sin(PI*travel.t))
      box(-13,cy-31,k,27,'#71445bdd'); box(13-k,cy-31,k,27,'#71445bdd')
      box(-14+k,cy-31,1,27,oak); box(13-k,cy-31,1,27,oak)
    }
    for(let i=0;i<26;i++){
      const dx=(i*57+round(2*cos(i+t*2)))%w-x, dy=19+(i*41)%max(8,h-y-19)
      box(dx,dy,2+i%8,1,i%3?'#ffa18d66':'#ffb376bb')
    }
    const home=done ? (quiet?1:min(1,arrived/2.5)) : 0
    const fx=done ? round(-x*.77*(1-home)) : -min(141,round(x*.64))+round(7*sin(t*.5))
    ferry(p,fx,31+round(sin(t*2)),t,done)
    if(done) {
      for(let i=0;i<6;i++){
        const px=(i%2?-1:1)*min(93+11*i,(i%2 ? x : w-x)-20)
        const py=-100-((i*77)%145)
        const age=quiet ? .5 : (arrived/2+i*.33)%1.65
        if(age>1) continue
        c.globalAlpha=1-age*.85
        for(let j=0;j<20;j++){
          const rad=age*(j%2 ? 25 : 36)
          star(px+cos(j*PI*.1)*rad,py+sin(j*PI*.1)*rad+age*age*10,
            [lemon,'#fe8c80','#9df6dc'][i%3],age<.55?1:0)
        }
      }
      c.globalAlpha=1
    }
  }
}
