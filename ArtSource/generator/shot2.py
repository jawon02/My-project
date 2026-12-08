import asyncio
from playwright.async_api import async_playwright
async def main():
    async with async_playwright() as p:
        b=await p.chromium.launch(executable_path="/usr/bin/google-chrome")
        pg=await b.new_page(viewport={"width":1800,"height":1200})
        await pg.goto("file:///home/claude/phase9a/verify.html"); await pg.wait_for_timeout(1000)
        await pg.locator("#v1").screenshot(path="out/06_9B_card_assembly.png")
        await pg.locator("#v2").screenshot(path="out/07_9B_icons_magiccircle.png")
        await b.close()
asyncio.run(main())
