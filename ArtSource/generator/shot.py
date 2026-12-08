import asyncio, sys
from playwright.async_api import async_playwright
async def main():
    async with async_playwright() as p:
        b = await p.chromium.launch(executable_path="/usr/bin/google-chrome")
        pg = await b.new_page(viewport={"width":1800,"height":1200})
        await pg.goto("file:///home/claude/phase9a/sheets.html"); await pg.wait_for_timeout(800)
        for i,name in [("palette","01_palette"),("cards","02_card_multiply"),("enemy","03_slime_intents"),("layoutsheet","04_battle_layout_sheet")]:
            await pg.locator("#"+i).screenshot(path=f"out/{name}.png")
        pg2 = await b.new_page(viewport={"width":1920,"height":1080})
        await pg2.goto("file:///home/claude/phase9a/layout_only.html"); await pg2.wait_for_timeout(800)
        await pg2.screenshot(path="out/05_battle_layout_1920x1080.png")
        await b.close()
asyncio.run(main())
