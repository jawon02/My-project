import asyncio
from playwright.async_api import async_playwright
async def main():
    async with async_playwright() as p:
        b=await p.chromium.launch(executable_path="/usr/bin/google-chrome")
        pg=await b.new_page(viewport={"width":1800,"height":1200})
        await pg.goto("file:///home/claude/phase9c/c9final.html"); await pg.wait_for_timeout(1500)
        for i,n in [("F1","14_9C_final_card_sans"),("F2","15_9C_final_slime_before_after"),("F3","16_9C_final_background_before_after")]:
            await pg.locator("#"+i).screenshot(path=f"final/{n}.png")
        for n,f in [("17_9C_final_battle_screen","battle_final"),("18_9C_battle_screen_P2_reference","battle_candidate")]:
            q=await b.new_page(viewport={"width":1920,"height":1080}); await q.goto(f"file:///home/claude/phase9c/{f}.html"); await q.wait_for_timeout(1500)
            await q.screenshot(path=f"final/{n}.png"); await q.close()
        for n in ["final_card_380","final_cardUp_380","final_card_190","final_cardUp_190"]:
            q=await b.new_page(viewport={"width":400,"height":600}); await q.goto(f"file:///home/claude/phase9c/{n}.html"); await q.wait_for_timeout(700)
            await q.locator("#c").screenshot(path=f"final/19_{n}.png",omit_background=True); await q.close()
        await b.close()
asyncio.run(main())
