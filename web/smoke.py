"""Play a local, published build through native controls in mobile browser engines."""

import os
import json
import sys
import threading
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

from playwright.sync_api import expect, sync_playwright


class StaticHost(SimpleHTTPRequestHandler):
    def log_message(self, fmt, *args):
        if int(args[1]) >= 400:
            super().log_message(fmt, *args)


def play(browser, url):
    errors = []
    page = browser.new_page(
        viewport={"width": 393, "height": 852}, is_mobile=True, has_touch=True,
        device_scale_factor=2, reduced_motion="reduce", locale="sv-SE"
    )
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    page.on("response", lambda r: errors.append(f"{r.status} {r.url}") if r.status >= 400 else None)
    page.goto(url)
    button = lambda name: page.get_by_role("button", name=name, exact=True)
    action = lambda key: page.locator(f'[data-action="{key}"]')
    status = page.get_by_role("status")
    expect(page.get_by_role("heading", name="Floor Stories")).to_be_attached(timeout=20_000)
    expect(button("Textversion och tangentbord")).to_be_visible()
    # Accessible controls can work even if the canvas font failed to load.
    # Check for real light glyphs in the centre of the first green button.
    if not action("lobby").evaluate("""button => {
        const c = document.querySelector('#city'), r = c.getBoundingClientRect()
        const b = button.getBoundingClientRect(), sx = c.width / r.width, sy = c.height / r.height
        const data = c.getContext('2d').getImageData(
          (b.left + b.width * .2 - r.left) * sx, (b.top + b.height * .2 - r.top) * sy,
          b.width * .6 * sx, b.height * .6 * sy).data
        let white = 0, dark = 0
        for (let i = 0; i < data.length; i += 4) {
          if (data[i] > 210 && data[i+1] > 210 && data[i+2] > 210) white++
          if (data[i] < 80 && data[i+1] < 155) dark++
        }
        return white > 25 && dark > white
    }"""):
        raise AssertionError("Missing visual label on the build button")
    action("lobby").tap()
    expect(status).to_contain_text("Lobbyn")
    button("Pausa").tap()
    action("build-2").tap()
    action("build-3").tap()
    action("build-5").tap()
    button("Hissar").tap()
    action("upgrade").tap()
    expect(status).to_contain_text("sex")
    action("lift").tap()
    expect(status).to_contain_text("saknas")
    action("access").tap()
    expect(page.locator("#lifts")).to_contain_text("6 platser")
    expect(page.locator("#rooms li")).to_have_count(4)

    # The house proposes a specific improvement for a resident we can visit.
    page.keyboard.press("5")
    expect(button("Huset")).to_have_attribute("aria-pressed", "true")
    expect(page.locator("#selection")).to_contain_text("Alva Lind")
    action("decide-line-2").tap()
    expect(status).to_contain_text("ljudisolering")
    expect(page.locator("#selection")).to_contain_text("Inga bullerärenden")
    page.keyboard.press("ArrowRight")
    action("decide-flex-on").tap()
    expect(action("decide-flex-off")).to_be_visible()
    action("decide-flex-off").tap()
    page.keyboard.press("ArrowRight")
    expect(page.locator("#selection")).to_contain_text("Energikoll")

    # Convert an office with the full text interface, start a new day and check persistence.
    page.locator('[data-room="room-3"]').tap()
    action("convert").tap()
    expect(page.locator('[data-room="room-3"]')).to_contain_text("Bostad")
    page.keyboard.press("3")
    expect(button("Folk")).to_have_attribute("aria-pressed", "true")
    action("memory").tap()
    expect(page.locator("#selection")).to_contain_text("isolerade")
    first = page.locator("#selection").inner_text()
    page.keyboard.press("ArrowRight")
    expect(page.locator("#selection")).not_to_have_text(first)
    # The speech belongs to a real person. Reading freezes the clock without
    # undoing a manual pause. A friendship travels with the existing save.
    page.keyboard.press("ArrowLeft")
    action("talk").focus()
    page.keyboard.press("Enter")
    expect(action("talk-back")).to_be_focused()
    expect(page.locator("#selection")).to_contain_text("väggklockan")
    action("connections").tap()
    expect(page.locator("#selection")).to_contain_text("presentera oss")
    page.locator('[data-action^="introduce-"]').tap()
    expect(page.locator("#selection")).to_contain_text("blev vänner i dag")
    page.locator('[data-action^="visit-"]').tap()
    expect(page.locator("#selection")).to_contain_text("Alva Lind")
    expect(button("Fortsätt")).to_be_visible()
    page.keyboard.press("ArrowLeft")
    page.keyboard.press("3")
    action("speed").tap()
    action("speed").tap()
    expect(page.locator("#numbers")).to_contain_text("Dag 2", timeout=50_000)
    button("Pausa").tap()
    offline = browser.browser_type.name == "chromium"
    if offline:
        page.wait_for_function("!!navigator.serviceWorker.controller")
        page.context.set_offline(True)
    page.reload()
    expect(button("Visa bildläge")).to_be_visible(timeout=20_000)
    expect(page.locator("#numbers")).to_contain_text("Dag 2")
    expect(page.locator('[data-room="room-3"]')).to_contain_text("Bostad")
    expect(page.locator("#lifts")).to_contain_text("6 platser")

    expect(page.locator("#paper")).to_contain_text("Dag 1")
    page.keyboard.press("3")
    action("memory").tap()
    expect(page.locator("#selection")).to_contain_text("presenterad")
    action("memory").tap()
    expect(page.locator("#selection")).to_contain_text("isolerade")
    if offline:
        assert page.evaluate("!navigator.onLine")
        page.context.set_offline(False)
        print("Reopened offline on day two.")

    # Export an actual save, reject a false census and cancel a valid import.
    transfer = page.locator("#transfer summary")
    transfer.click()
    with page.expect_download() as downloaded:
        page.locator("#export").click()
    data = downloaded.value.path().read_bytes()
    record = json.loads(data)
    assert record["day"] == 2 and record["expectedRevision"] == 0
    def select_file(payload):
        page.locator("#import").set_input_files({
            "name": "Solkajen.json", "mimeType": "application/json", "buffer": payload
        })
    select_file(json.dumps({**record, "people": 999}).encode())
    expect(page.locator("#file-result")).to_contain_text("inte att läsa")
    expect(page.locator("#replace")).to_be_hidden()
    select_file(data)
    expect(page.locator("#keep")).to_be_focused()
    page.keyboard.press("Enter")
    expect(page.locator("#replace")).to_be_hidden()
    expect(page.locator("#rooms li")).to_have_count(4)
    transfer.click()

    # A destructive action offers cancel first, and never fires on the first press.
    page.locator('[data-room="room-4"]').click()
    action("remove").focus()
    page.keyboard.press("Enter")
    expect(action("back")).to_be_focused()
    page.keyboard.press("Enter")
    expect(page.locator('[data-room="room-4"]')).to_contain_text("Kafé")
    action("remove").focus()
    page.keyboard.press("Enter")
    page.keyboard.press("Tab")
    expect(action("confirm-remove")).to_be_focused()
    page.keyboard.press("Enter")
    expect(page.locator('[data-room="room-4"]')).to_contain_text("Ledigt")

    # Narrow text reflows. Reset needs confirmation, and cancelling preserves the tower.
    page.set_viewport_size({"width": 320, "height": 590})
    if page.evaluate("document.documentElement.scrollWidth > innerWidth"):
        raise AssertionError("The text interface overflows horizontally")
    page.keyboard.press("4")
    action("reset").click()
    expect(action("cancel")).to_be_focused()
    page.keyboard.press("Enter")
    expect(page.locator("#rooms li")).to_have_count(4)
    action("reset").click()
    action("confirm").click()
    expect(action("lobby")).to_be_visible()
    transfer.click()
    select_file(data)
    expect(page.locator("#keep")).to_be_focused()
    page.locator("#replace").click()
    expect(page.locator("#numbers")).to_contain_text("Dag 2")
    expect(page.locator("#rooms li")).to_have_count(4)
    page.locator("#recover").click()
    expect(page.locator("#keep")).to_be_focused()
    page.locator("#replace").click()
    expect(action("lobby")).to_be_visible()
    transfer.click()
    print("File export, validation, cancel, import and undo passed.")
    button("Visa bildläge").tap()

    # Real Tab/Enter activation of the visual layout after rotating the viewport.
    page.set_viewport_size({"width": 852, "height": 393})
    button("Huset").focus()
    page.keyboard.press("Tab")
    expect(action("lobby")).to_be_focused()
    page.keyboard.press("Enter")
    expect(action("build-2")).to_be_visible()
    page.set_viewport_size({"width": 1280, "height": 720})
    page.keyboard.press("1")
    action("build-4").click()
    expect(status).to_contain_text("Butik")
    expect(page.locator("#warning")).to_be_hidden()
    if errors:
        raise AssertionError(errors)
    print("Tower, earnings, access, lifts, conversion, save/restore and reset passed.")


def conversations(browser, url):
    # Intercept every external request. CI never reaches Workers AI.
    page = browser.new_page(viewport={"width": 320, "height": 590}, service_workers="block")
    calls, errors = [], []
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    endpoint = "https://floor-stories-voices-dev.erik-jansson-ux.workers.dev/v1/voice"

    def respond(route):
        req = route.request
        calls.append((req.url, req.method, req.post_data, req.headers.get("referer"), req.headers.get("cookie")))
        reply = dict(scene="noise:0:1", topic="noise", source="gateway",
                     line="Jag känner igen varje stol.", wish="En mjuk matta i kaféet.")
        if len(calls) >= 2:
            reply.update(scene=req.post_data, topic="quiet", source="saved",
                         line="Nu hör jag väggklockan.", wish="En kopp kaffe på balkongen.")
        if len(calls) == 3:
            reply.update(line="Oväntad replik", action="buy")
        route.fulfill(json=reply, headers={"Access-Control-Allow-Origin": "*"})

    page.route("https://**/*", respond)
    action = lambda key: page.locator(f'[data-action="{key}"]')
    page.goto(url)
    action("lobby").click(timeout=20_000)
    action("pause").click()
    action("build-2").click()
    action("access").click()
    action("tab-2").click()
    action("talk").click()
    expect(action("voice")).to_have_count(0)
    original = page.evaluate("JSON.stringify(localStorage)")
    page.goto(url + "gemma/")
    speaker = page.get_by_role("dialog", name="Alva Lind")
    ask = page.locator("#ask")
    expect(speaker).to_be_visible(timeout=20_000)
    expect(ask).to_be_focused()
    expect(page.locator("#situation")).to_contain_text("Ljudet")
    assert not calls
    assert speaker.evaluate("e => e.scrollWidth <= e.clientWidth")
    page.keyboard.press("p")
    page.keyboard.press("Enter")
    expect(page.locator("#answer")).to_contain_text("varje stol")
    expect(ask).to_contain_text("din dag")
    page.keyboard.press("Enter")
    expect(page.locator("#answer")).to_contain_text("mjuk matta")
    page.keyboard.press("Escape")
    expect(action("voice")).to_be_focused()
    action("voice").click()
    expect(page.locator("#source")).to_contain_text("sparat svar")
    page.locator("#line-home").click()
    expect(ask).to_be_focused()
    expect(page.locator("#situation")).to_contain_text("ljudisolering")
    expect(page.locator("#answer")).to_be_empty()
    assert calls == [(endpoint, "POST", "noise:0:1", None, None)], calls
    ask.click()
    expect(page.locator("#answer")).to_contain_text("väggklockan")
    expect(page.locator("#line-home")).to_be_hidden()
    assert calls[1] == (endpoint, "POST", "quiet:0:1", None, None)
    page.locator("#leave").click()

    action("connections").click()
    page.locator('[data-action^="introduce-"]').click()
    action("talk-back").click()
    action("voice").click()
    ask.click()
    expect(page.locator("#source")).to_contain_text("Lokalt svar")
    expect(page.locator("#answer")).not_to_contain_text("Oväntad")
    assert len(calls) == 3 and calls[2][2] == "quiet:1:1", calls
    page.locator("#leave").click()
    action("access").click()
    expect(page.locator("#transfer")).to_be_hidden()
    assert page.evaluate("JSON.stringify(localStorage)") == original

    page.locator("#demo a").click()
    expect(page.locator("#rooms li")).to_have_count(2, timeout=20_000)
    expect(page.locator("#people li")).to_have_count(3)
    expect(page.locator("#demo")).to_be_hidden()
    action("tab-2").click()
    action("talk").click()
    action("voice").click()
    page.context.set_offline(True)
    ask.click()
    expect(page.locator("#source")).to_contain_text("Lokalt svar")
    expect(page.locator("#answer")).not_to_be_empty()
    page.context.set_offline(False)
    assert len(calls) == 3 and not errors, (calls, errors)

    # Reproduce a cached older client sharing this origin with the pilot.
    page.goto(url + "gemma/")
    expect(speaker).to_be_visible(timeout=20_000)
    legacy = (Path(__file__).parents[1] / "tests" / "Simulation" / "tower-v2.txt").read_text().strip()
    page.evaluate("""file => {
        localStorage.removeItem('floor-stories.tower.v3')
        localStorage.setItem('floor-stories.tower.v1', file)
    }""", legacy)
    page.goto(url + "gemma/?torn=1")
    expect(page.locator("#numbers")).to_contain_text("Dag 17", timeout=20_000)
    expect(page.locator("#people li")).to_have_count(22)
    action("pause").click()
    page.goto(url + "gemma/")
    expect(speaker).to_be_visible(timeout=20_000)
    assert page.evaluate("localStorage.getItem('floor-stories.tower.v1')") == legacy
    assert page.evaluate("!!localStorage.getItem('floor-stories.tower.v3')")
    assert len(calls) == 3 and not errors, (calls, errors)
    page.close()
    print("Gemma demo, isolation, follow-up, cached reply, invalid output and offline fallback passed.")


if __name__ == "__main__":
    root = Path(sys.argv[1]).resolve()
    if not (root / "index.html").is_file():
        sys.exit("Pass the published wwwroot directory.")
    # Serve under a subpath so accidental root-relative assets fail the test.
    serve = partial(StaticHost, directory=str(root.parent))
    with ThreadingHTTPServer(("127.0.0.1", 0), serve) as server, sync_playwright() as p:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        for name in sys.argv[2:] or ["chromium"]:
            if name not in ("chromium", "webkit"):
                sys.exit("Choose chromium or webkit")
            print("Playing in", name, flush=True)
            with getattr(p, name).launch(executable_path=os.getenv(name.upper() + "_PATH")) as browser:
                conversations(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                play(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
        server.shutdown()
