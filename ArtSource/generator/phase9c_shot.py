import asyncio
from playwright.async_api import async_playwright
async def main():
    async with async_playwright() as p:
        b=await p.chromium.launch(executable_path="/usr/bin/google-chrome")
        pg=await b.new_page(viewport={"width":1800,"height":1200})
        await pg.goto("file:///home/claude/phase9c/c9.html"); await pg.wait_for_timeout(1200)
        for i,n in [("A","08_9C_A_card_final"),("D","09_9C_D1_font_compare"),("B","10_9C_B_enemy_slot")]:
            await pg.locator("#"+i).screenshot(path=f"out/{n}.png")
        for n,f in [("11_9C_C_battle_screen","battle_raw"),("12_9C_C_battle_screen_dimmed","battle_dim")]:
            q=await b.new_page(viewport={"width":1920,"height":1080})
            await q.goto(f"file:///home/claude/phase9c/{f}.html"); await q.wait_for_timeout(1200)
            await q.screenshot(path=f"out/{n}.png"); await q.close()
        for n in ["card_multiply_380","card_multiplyUp_380","card_multiply_190","card_multiplyUp_190","card_multiplyUp_190_sans"]:
            q=await b.new_page(viewport={"width":400,"height":600})
            await q.goto(f"file:///home/claude/phase9c/{n}.html"); await q.wait_for_timeout(600)
            await q.locator("#c").screenshot(path=f"out/{n}.png",omit_background=True); await q.close()
        await b.close()
asyncio.run(main())
