# SVG → PNG (투명 배경), 원본 지정 크기 그대로
import asyncio, os, re
from playwright.async_api import async_playwright
SRC="ArtSource/svg"; DST="png"
DEST={"CardFrame":"Cards/Frames","CardNameBanner":"Cards/Frames","Intent":"Icons/Intent","CardType":"Icons/CardType","MagicCircle":"MagicCircles"}
async def main():
    async with async_playwright() as p:
        b = await p.chromium.launch(executable_path="/usr/bin/google-chrome")
        for f in sorted(os.listdir(SRC)):
            s=open(os.path.join(SRC,f),encoding="utf-8").read()
            w,h=map(int,re.search(r'width="(\d+)" height="(\d+)"',s).groups())
            pg=await b.new_page(viewport={"width":w,"height":h})
            await pg.set_content(f'<html><body style="margin:0;background:transparent">{s}</body></html>')
            await pg.wait_for_timeout(150)
            key=[k for k in DEST if f.startswith(k)][0]
            out=os.path.join(DST,DEST[key]); os.makedirs(out,exist_ok=True)
            await pg.screenshot(path=os.path.join(out,f[:-4]+".png"),omit_background=True,clip={"x":0,"y":0,"width":w,"height":h})
            await pg.close()
        await b.close()
asyncio.run(main())
