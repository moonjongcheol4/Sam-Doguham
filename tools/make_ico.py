"""아이콘 만들기: 그림(icons.py) → icons.zip(세트별 ico·png) + icon.ico"""
import io,struct,subprocess,zipfile,sys
import icons as I
from icons import *
from PIL import Image
ID=dict(sam="sam",qr="qr",pdf="pdf",neis="neis",gong="pumui",han="hangul",att="attendance",odab="odab",sci="science",timer="timer",pick="pick",seat="seat",cls="class",photo="photo",egg="egg",pass_="pass")
_face=I.face
def small_B(k):
    c=COL[k];d=mix(c,"#000000",.28)
    if k=="qr":
        q=lambda x,y:rc(x,y,24,24,5,c)+rc(x+7,y+7,10,10,1.5,W)
        return rc(12,2,72,92,15,d)+rc(19,10,58,70,6,W)+q(22,15)+q(50,15)+q(22,47)+rc(50,47,24,24,5,Y)
    if k=="gong":
        return rc(8,3,66,88,10,mix(c,W,.8))+pa("M8 15 Q8 3 20 3 H62 Q74 3 74 15 V29 H8 Z",c)+ln("M22 45 H58 M22 63 H36",mix(c,W,.3),8)+ci(66,69,25,R)+ci(66,69,10,W)
    if k=="odab": # 줄과 제목표를 빼고 X를 크게
        return rc(12,4,76,88,12,c)+rc(12,4,18,88,9,d)+rc(34,18,46,52,6,W)+ln("M46 33 L68 55 M68 33 L46 55",R,10)
    if k=="pdf": # 글자 대신 굵은 줄
        return rc(32,3,56,72,10,mix(c,W,.45))+pa("M20 14 H52 L76 38 V83 Q76 93 66 93 H20 Q9 93 9 83 V25 Q9 14 20 14 Z",c)+pa("M52 14 L76 38 H60 Q52 38 52 30 Z",mix(c,W,.75))+ln("M25 54 H59 M25 72 H47",W,8)
    if k=="photo": # 사람 그림을 빼고 칸만 크게
        return '<g transform="rotate(-8 48 48)">'+rc(22,1,52,94,8,c)+"".join(rc(29,8+i*21.5,38,17,3,W) for i in range(4))+'</g>'
    return B(k)
def small_C(k):
    I.face=lambda x,y,s=1,c=INK,ch=None:_face(x,y,s*1.28,c,None)   # 볼터치를 빼고 표정을 크게
    try: return C(k)
    finally: I.face=_face
def png(body,s):
    svg=f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 96 96" width="{s*4}" height="{s*4}">{body}</svg>'
    b=subprocess.run(["rsvg-convert"],input=svg.encode(),capture_output=True,check=True).stdout
    im=Image.open(io.BytesIO(b)).convert("RGBa")       # 곱한 알파로 줄여야 가장자리가 안 탁해진다
    return im.resize((s,s),Image.BOX).convert("RGBA")
def ico(ims):
    out=[];
    for im in ims:
        s=im.width
        if s>=256: f=io.BytesIO();im.save(f,"PNG",optimize=True);data=f.getvalue()
        else:
            px=im.transpose(Image.FLIP_TOP_BOTTOM).tobytes("raw","BGRA")
            a=im.transpose(Image.FLIP_TOP_BOTTOM).getchannel("A");row=(s+31)//32*4;m=bytearray(row*s)
            for y in range(s):
                for x in range(s):
                    if a.getpixel((x,y))==0:m[y*row+x//8]|=128>>x%8
            data=struct.pack("<IiiHHIIiiII",40,s,s*2,1,32,0,len(px)+len(m),0,0,0,0)+px+bytes(m)
        out.append((s,data))
    h=struct.pack("<HHH",0,1,len(out));off=6+16*len(out)
    for s,d in out: h+=struct.pack("<BBBBHHII",s%256,s%256,0,0,1,32,len(d),off);off+=len(d)
    return h+b"".join(d for _,d in out)
if __name__=="__main__":
    dst=sys.argv[1];z=zipfile.ZipFile(dst+"/Assets/icons.zip","w",zipfile.ZIP_DEFLATED,compresslevel=9)
    def put(n,d): z.writestr(zipfile.ZipInfo(n,(2026,1,1,0,0,0)),d,zipfile.ZIP_DEFLATED)
    for r,(name,big,sm) in enumerate((("object",B,small_B),("friend",C,small_C))):
        for i,(k,t) in enumerate(ID.items()):
            ims=[png((sm if s<=24 else big)(k),s) for s in(16,20,24,32,40,48,64,128,256)]
            data=ico(ims);put(f"{name}/{t}.ico",data)
            b=io.BytesIO();ims[-1].save(b,"PNG",optimize=True);put(f"{name}/{t}.png",b.getvalue())
            if name=="object" and t=="sam": open(dst+"/icon.ico","wb").write(data)
    z.close()
