"""Play a local, published build through native controls in mobile browser engines."""

import os
import json
import sys
import threading
from functools import partial
from http.server import SimpleHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path

from playwright.sync_api import expect, sync_playwright


class GameServer(ThreadingHTTPServer):
    # Leave room for parallel WASM requests while the old document's worker
    # is still installing its 24-file cache during a navigation.
    request_queue_size = 64


class StaticHost(SimpleHTTPRequestHandler):
    # Reuse connections when WebKit requests many assemblies at once.
    protocol_version = "HTTP/1.1"
    disable_nagle_algorithm = True

    def log_message(self, fmt, *args):
        if int(args[1]) >= 400:
            super().log_message(fmt, *args)


def game_page(browser, **options):
    page = browser.new_page(**options)
    # Distinguish boot errors from a failed save upgrade or a missing control.
    page.on("console", lambda m: print("Browser error", m.text[:300], flush=True) if m.type == "error" else None)
    page.on("requestfailed", lambda r: print("Asset failed", r.url, r.failure, flush=True)
            if "/_framework/" in r.url else None)
    return page


def runtime_recovery(browser, url):
    # Cover both runtime failures. On a second failure, offer a manual retry
    # without entering a reload loop or overwriting the player's save.
    page = browser.new_page(service_workers="block")
    starts = []

    def load_runtime(route):
        starts.append(route.request.url)
        if len(starts) <= 2:
            failure = ("throw new WebAssembly.RuntimeError('startup')" if browser.browser_type.name == "chromium"
                       else "throw {name: 'ExitStatus', status: 1}")
            route.fulfill(content_type="text/javascript", body=failure)
        else:
            route.continue_()

    page.route("**/_framework/dotnet.js", load_runtime)
    page.add_init_script("""if (!history.state?.floorBootRetry)
        localStorage.setItem('floor-stories.tower.v5', 'protected')""")
    page.goto(url + "en/plans/gemma/?visit=1", wait_until="commit")
    retry = page.get_by_role("button", name="Try again")
    expect(retry).to_be_visible(timeout=10_000)
    assert len(starts) == 2, starts
    assert page.evaluate("localStorage.getItem('floor-stories.tower.v5')") == "protected"
    retry.click()
    expect(page.locator("#demo")).to_contain_text("Open house", timeout=20_000)
    assert len(starts) == 3 and not page.evaluate("history.state?.floorBootRetry")
    assert page.evaluate("localStorage.getItem('floor-stories.tower.v5')") == "protected"
    page.close()
    print("One automatic restart, manual recovery and save protection passed.")


def lantern_night(browser, url):
    errors = []
    page = game_page(browser, viewport={"width": 390, "height": 780}, is_mobile=True, has_touch=True,
                     device_scale_factor=2, reduced_motion="reduce")
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    page.on("response", lambda r: errors.append(r.url) if r.status >= 400 else None)
    page.on("request", lambda r: errors.append(r.url) if not r.url.startswith(url) else None)
    page.add_init_script("""Object.defineProperty(navigator,'share',{
        value: async data => { window.invitation = data }
    })""")
    page.goto(url + "play/")
    find = page.locator
    expect(find("#count")).to_have_text("0/6")
    page.evaluate("localStorage.setItem('floor-stories.tower.v5','protected')")
    page.evaluate("localStorage.setItem('floor-stories.tower.v4','also protected')")
    expect(find("#seats button").first).to_have_accessible_name("Take Alva to floor 1")
    assert page.evaluate("""() => document.documentElement.scrollWidth <= innerWidth &&
        document.querySelector('#seats').getBoundingClientRect().bottom <= innerHeight &&
        document.querySelector('[data-floor="3"]').getBoundingClientRect().height >= 43""")
    find("#seats button").last.tap()
    expect(find("#distance")).to_have_text("4")
    find("#undo").tap()
    expect(find("#distance")).to_have_text("0")
    find("#help").tap()
    find("#keys").uncheck()
    find("#back").tap()
    page.keyboard.press("1")
    expect(find("#count")).to_have_text("0/6")
    find("#help").tap()
    find("#keys").check()
    find("#back").tap()
    find("#language").tap()
    expect(find("html")).to_have_attribute("lang", "sv")
    page.keyboard.press("1")
    expect(find("#count")).to_have_text("1/6")
    page.set_viewport_size({"width": 844, "height": 390})
    for floor in [3, 5, 4, 2, 0]:
        find(f'[data-floor="{floor}"]').tap()
    expect(find("#award")).to_contain_text("★★★")
    expect(find("#distance")).to_have_text("10")
    find("#next").tap()
    expect(find("#count")).to_have_text("0/8")
    find("#share").tap()
    assert page.evaluate("window.invitation.url") == url + "play/?lang=sv&night=2"
    assert "protected" not in page.evaluate("JSON.stringify(window.invitation)")
    page.set_viewport_size({"width": 320, "height": 568})
    expect(find("#seats button").first).to_be_in_viewport()
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
    if browser.browser_type.name == "chromium":
        page.wait_for_function("!!navigator.serviceWorker.controller")
        page.context.set_offline(True)
        page.reload()
        expect(find("#count")).to_have_text("0/8")
        expect(find("html")).to_have_attribute("lang", "sv")
        page.context.set_offline(False)
    page.set_viewport_size({"width": 390, "height": 780})
    for floor in [3, 2, 1, 2, 5, 4, 3, 0]:
        page.keyboard.press(str(floor))
    expect(find("#award")).to_contain_text("★★★")
    find("#next").tap()
    for floor in [2, 5, 4, 2, 1, 0, 3, 4, 3]:
        page.keyboard.press(str(floor))
    expect(find("#count")).to_have_text("10/10")
    expect(find("#award")).to_contain_text("★★★")
    find("#tomorrow").tap()
    action = lambda key: find(f'[data-action="{key}"]')
    expect(find("#queues")).to_be_visible(timeout=20_000)
    find('[aria-controls="equipment"]').tap()
    expect(action("upgrade")).to_be_visible()
    expect(action("pause")).to_have_text("Resume")
    expect(find("#rush")).to_be_visible()
    action("access").tap()
    expect(find("#numbers")).to_contain_text("5,672 kr")
    action("access").tap()
    action("upgrade").tap()
    action("access").tap()
    expect(find("#lifts")).to_contain_text("6 places")
    expect(find("#rooms li")).to_have_count(10)
    # A quicker recovery changes rental income. The upgrade still costs 2,400 kr.
    expect(find("#numbers")).to_contain_text("3,272 kr")
    find('[aria-controls="queues"]').tap()
    find("#calls button").first.tap()
    expect(find("#dispatch-hint")).to_contain_text("Next suitable car")
    action("pause").tap()
    expect(find("#rush")).to_be_hidden()
    expect(find("#arrival")).to_contain_text("boarded lift", timeout=15_000)
    page.reload()
    expect(action("pause")).to_be_visible(timeout=20_000)
    expect(find("#lifts")).to_contain_text("6 places")
    expect(find("#rush")).to_be_hidden()
    assert page.evaluate("!!localStorage.getItem('floor-stories.quay.v6')")
    assert page.evaluate("localStorage.getItem('floor-stories.tower.v5')") == "protected"
    assert page.evaluate("localStorage.getItem('floor-stories.tower.v4')") == "also protected"
    assert not errors, errors
    page.goto(url + "play/")
    page.emulate_media(reduced_motion="no-preference")
    find("#seats button").first.tap()
    expect(find("#count")).to_have_text("1/6")
    assert not errors, errors
    page.close()
    print("Three lantern routes, language, offline chapter, morning queue and isolated saves passed.")


def start_tower(page, name="Solkajen"):
    field = page.locator("#tower-name")
    expect(field).to_be_visible(timeout=20_000)
    expect(field).to_have_value("Solkajen")
    field.fill(name)
    page.locator("#build-tower").click()
    expect(page.locator("#towers")).to_be_hidden()
    expect(page.locator('[data-action="towers"]')).to_contain_text(name)


def play(browser, url):
    errors = []
    page = game_page(browser,
        viewport={"width": 393, "height": 852}, is_mobile=True, has_touch=True,
        device_scale_factor=2, reduced_motion="reduce", locale="sv-SE"
    )
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    page.on("response", lambda r: errors.append(f"{r.status} {r.url}") if r.status >= 400 else None)
    page.goto(url)
    start_tower(page)
    button = lambda name: page.get_by_role("button", name=name, exact=True)
    action = lambda key: page.locator(f'[data-action="{key}"]')
    status = page.get_by_role("status")
    expect(page.get_by_role("heading", name="Floor Stories")).to_be_attached(timeout=20_000)
    # Exercise the English interface even on a Swedish device.
    expect(page.locator("html")).to_have_attribute("lang", "en-GB")
    expect(button("Text view and keyboard help")).to_be_visible()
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
    action("tab-stats").tap()
    expect(page.locator("#average")).to_have_text("—")
    expect(action("tab-4")).to_have_attribute("aria-pressed", "true")
    action("tab-2").tap()
    page.locator('#directory-nav [aria-controls="places"]').tap()
    expect(page.locator("#no-places")).to_contain_text("Build an office")
    action("tab-0").tap()
    action("lobby").tap()
    expect(status).to_contain_text("Lobby")
    button("Pause").tap()
    action("build-2").tap()
    action("build-3").tap()
    action("build-5").tap()
    button("Lifts").tap()
    page.locator('[aria-controls="equipment"]').tap()
    action("upgrade").tap()
    expect(status).to_contain_text("six")
    action("lift").tap()
    expect(status).to_contain_text("You need another")
    action("access").tap()
    expect(page.locator("#lifts")).to_contain_text("6 places")
    expect(page.locator("#rooms li")).to_have_count(4)

    # The house proposes a specific improvement for a resident we can visit.
    page.keyboard.press("5")
    expect(button("Tower")).to_have_attribute("aria-pressed", "true")
    expect(page.locator("#selection")).to_contain_text("Alva Lind")
    action("decide-line-2").tap()
    expect(status).to_contain_text("soundproof")
    expect(page.locator("#selection")).to_contain_text("No noise complaints")
    page.keyboard.press("ArrowRight")
    action("decide-flex-on").tap()
    expect(action("decide-flex-off")).to_be_visible()
    action("decide-flex-off").tap()
    page.keyboard.press("ArrowRight")
    expect(page.locator("#tower-desk")).to_contain_text("Energy")

    # Convert an office with the full text interface, start a new day and check persistence.
    page.locator('[data-room="room-3"]').tap()
    action("convert").tap()
    expect(page.locator('[data-room="room-3"]')).to_contain_text("Home")
    page.keyboard.press("3")
    expect(button("People")).to_have_attribute("aria-pressed", "true")
    expect(action("prev")).to_have_count(0)
    expect(action("next")).to_have_count(0)
    person = page.locator(".resident").first
    expect(person).to_contain_text("Alva")
    expect(person).to_contain_text("Floor 1")
    person.focus()
    page.keyboard.press("Enter")
    expect(person).to_have_attribute("aria-expanded", "true")
    action("memory").tap()
    expect(page.locator("#selection")).to_contain_text("soundproof walls")
    first = page.locator("#selection").inner_text()
    page.keyboard.press("ArrowRight")
    expect(page.locator("#selection")).not_to_have_text(first)
    # The speech belongs to a real person. Reading freezes the clock without
    # undoing a manual pause. A friendship travels with the existing save.
    page.keyboard.press("ArrowLeft")
    action("talk").focus()
    page.keyboard.press("Enter")
    expect(action("talk-back")).to_be_focused()
    expect(page.locator("#selection")).to_contain_text("clock")
    action("connections").tap()
    expect(page.locator("#selection")).to_contain_text("introduce us")
    page.locator('[data-action^="introduce-"]').tap()
    expect(page.locator("#selection")).to_contain_text("became friends today")
    page.locator('[data-action^="visit-"]').tap()
    expect(page.locator("#selection")).to_contain_text("Alva Lind")
    expect(button("Resume")).to_be_visible()
    page.keyboard.press("ArrowLeft")
    page.keyboard.press("3")
    action("speed").tap()
    action("speed").tap()
    expect(page.locator("#numbers")).to_contain_text("Day 2", timeout=50_000)
    button("Pause").tap()
    offline = browser.browser_type.name == "chromium"
    if offline:
        page.wait_for_function("!!navigator.serviceWorker.controller")
        page.context.set_offline(True)
    page.reload()
    expect(button("Show picture view")).to_be_visible(timeout=20_000)
    expect(page.locator("#numbers")).to_contain_text("Day 2")
    expect(page.locator('[data-room="room-3"]')).to_contain_text("Home")
    expect(page.locator("#lifts")).to_contain_text("6 places")

    expect(page.locator("#paper")).to_contain_text("Day 1")
    page.keyboard.press("3")
    page.locator(".resident").first.tap()
    action("memory").tap()
    expect(page.locator("#selection")).to_contain_text("introduced me")
    action("memory").tap()
    expect(page.locator("#selection")).to_contain_text("soundproof walls")
    # Introduce a second friend without replacing the first. Reading the
    # circle never announces every encounter over the live status.
    page.locator(".resident").first.tap()
    page.locator(".resident").first.tap()
    circle = page.locator("#circle")
    circle.locator("summary").tap()
    before = circle.locator("li").count()
    assert before >= 1 and circle.get_attribute("aria-live") is None
    invite = page.locator("#make-introduction")
    invite.focus()
    page.keyboard.press("Enter")
    expect(circle.locator("li")).to_have_count(before + 1)
    expect(circle.locator("summary")).to_be_focused()
    expect(circle).to_contain_text("You introduced them")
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
    assert downloaded.value.suggested_filename == "Solkajen-day-2.json"
    assert record["day"] == 2 and record["expectedRevision"] == 0
    def select_file(payload):
        page.locator("#import").set_input_files({
            "name": "Solkajen.json", "mimeType": "application/json", "buffer": payload
        })
    select_file(json.dumps({**record, "people": 999}).encode())
    expect(page.locator("#file-result")).to_contain_text("Cannot read")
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
    expect(page.locator('[data-room="room-4"]')).to_contain_text("Café")
    action("remove").focus()
    page.keyboard.press("Enter")
    page.keyboard.press("Tab")
    expect(action("confirm-remove")).to_be_focused()
    page.keyboard.press("Enter")
    expect(page.locator('[data-room="room-4"]')).to_contain_text("Vacant")

    # Separate slots keep the first game and its backup, even on a narrow phone.
    page.set_viewport_size({"width": 320, "height": 590})
    if page.evaluate("document.documentElement.scrollWidth > innerWidth"):
        raise AssertionError("The text interface overflows horizontally")
    page.keyboard.press("4")
    action("new-tower").click()
    page.keyboard.press("Escape")
    expect(page.locator("#rooms li")).to_have_count(4)
    action("towers").click()
    page.locator("#save-now").click()
    expect(page.locator("#save-message")).to_contain_text("Saved")
    page.locator("#another").click()
    page.locator("#tower-name").fill("solkajen")
    page.locator("#build-tower").click()
    expect(page.locator("#save-message")).to_contain_text("already")
    page.locator("#tower-name").fill("Björk & Ek")
    page.keyboard.press("Enter")
    expect(action("lobby")).to_be_visible()
    action("towers").click()
    page.locator("#rename").click()
    page.locator("#tower-name").fill("Ängen")
    page.locator("#build-tower").click()
    expect(action("towers")).to_contain_text("Ängen")
    page.reload()
    expect(action("towers")).to_contain_text("Ängen", timeout=20_000)
    action("towers").click()
    page.locator("#saved-towers button", has_text="Solkajen").click()
    expect(page.locator("#numbers")).to_contain_text("Day 2")
    expect(page.locator('[data-room="room-4"]')).to_contain_text("Vacant")
    action("towers").click()
    page.locator("#saved-towers button", has_text="Ängen").click()
    expect(action("lobby")).to_be_visible()
    transfer.click()
    select_file(data)
    expect(page.locator("#keep")).to_be_focused()
    page.locator("#replace").click()
    expect(page.locator("#numbers")).to_contain_text("Day 2")
    expect(page.locator("#rooms li")).to_have_count(4)
    page.locator("#recover").click()
    expect(page.locator("#keep")).to_be_focused()
    page.locator("#replace").click()
    expect(action("lobby")).to_be_visible()
    transfer.click()
    print("File export, validation, cancel, import and undo passed.")
    button("Show picture view").tap()

    # Real Tab/Enter activation of the visual layout after rotating the viewport.
    page.set_viewport_size({"width": 852, "height": 393})
    button("Plans").focus()
    page.keyboard.press("Tab")
    expect(action("lobby")).to_be_focused()
    page.keyboard.press("Enter")
    expect(action("build-2")).to_be_visible()
    page.set_viewport_size({"width": 1280, "height": 720})
    page.keyboard.press("1")
    action("build-4").click()
    expect(status).to_contain_text("Shop")
    expect(page.locator("#warning")).to_be_hidden()
    if errors:
        raise AssertionError(errors)
    print("Tower, earnings, access, lifts, conversion, save/restore and multiple towers passed.")


def community(browser, url):
    page = game_page(browser, viewport={"width": 320, "height": 568}, is_mobile=True,
                     has_touch=True, reduced_motion="reduce", service_workers="block")
    errors = []
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    legacy = (Path(__file__).resolve().parents[1] / "tests/Simulation/tower-v6.txt").read_text().strip()
    key = "floor-stories.tower.v6.12345678-1234-1234-1234-123456789abc"
    page.add_init_script(f"""if (!localStorage.getItem('{key}')) {{
        localStorage.setItem('{key}', '{legacy}')
        localStorage.setItem('floor-stories.current', '{key}')
    }}""")
    page.goto(url)
    action = lambda key: page.locator(f'[data-action="{key}"]')
    action("pause").tap(timeout=20_000)
    action("build-3").tap()
    action("build-2").tap()
    action("tab-2").tap()
    person = page.locator('[data-person="1"]')
    face = person.locator(".portrait").get_attribute("style")
    person.tap()
    expect(page.locator("#friend")).to_contain_text("Inez")
    expect(page.locator("#household")).to_contain_text("Jamal")
    pin = page.locator("#pin-person")
    pin.tap()
    expect(pin).to_have_text("Unpin Alva")
    expect(pin).to_be_focused()
    pinned = page.locator("#pinned button")
    expect(pinned).to_have_text("Alva Lind")
    panel = page.locator("#life")
    opener = page.locator("#life-open")
    opener.tap()
    expect(panel).to_be_visible()
    expect(page.locator("#life-apply")).to_be_disabled()
    page.keyboard.press("Escape")
    expect(opener).to_be_focused()

    def change(value):
        opener.tap()
        page.locator("#life-choice").select_option(value)
        assert panel.evaluate("p => p.scrollWidth <= p.clientWidth + 1")
        page.locator("#life-apply").tap()
        expect(panel).to_be_hidden()

    change("job-4")
    expect(person).to_contain_text("Work on Floor 2 left")
    change("home-5")
    expect(person).to_contain_text("Home on Floor 2 right")
    assert page.evaluate("key => localStorage.getItem(key)", key) == legacy
    assert page.evaluate("key => !!localStorage.getItem(key)", key.replace("v6", "v11"))
    page.reload()
    action("pause").tap(timeout=20_000)
    action("access").tap()
    page.locator('[data-room="room-4"]').tap()
    action("room-people").tap()
    expect(page.locator(".resident:visible")).to_have_count(8)
    expect(person).to_contain_text("Home on Floor 2 right")
    expect(person).to_contain_text("Work on Floor 2 left")
    assert person.locator(".portrait").get_attribute("style") == face
    expect(pinned).to_have_text("Alva Lind")
    pinned.tap()
    expect(person).to_be_focused()
    expect(page.locator("#whole-tower")).to_be_hidden()
    expect(page.locator("#friend")).to_contain_text("Inez")
    page.locator("#circle summary").tap()
    page.locator('#relations [data-link="4"] button').tap()
    expect(page.locator('[data-person="4"]')).to_be_focused()
    expect(page.locator("#whole-tower")).to_be_hidden()
    expect(page.locator("#friend")).to_contain_text("Alva")
    page.locator('[data-room="room-4"]').tap()
    action("convert").tap()
    action("tab-stats").tap()
    page.locator("#find-budgets").tap()
    expect(page.locator("#find-person")).to_have_value("cutting back")
    expect(page.locator(".resident:visible").first).to_be_focused()
    expect(person).to_contain_text("Looking for work")
    expect(person).to_contain_text("Cutting back")
    pinned.tap()
    expect(page.locator("#find-person")).to_have_value("")
    expect(page.locator("#wellbeing")).to_contain_text("Cutting back. Looking for work")
    pin.tap()
    expect(page.locator("#pinned")).to_be_hidden()
    pin.tap()
    page.locator("#past summary").tap()
    expect(page.locator("#former li")).to_have_count(7)
    change("home-0")
    expect(page.locator("#pinned")).to_be_hidden()
    expect(page.locator("#former li")).to_have_count(8)
    page.locator('[data-person="4"]').tap()
    page.locator("#circle summary").tap()
    past = page.locator('#relations [data-link="1"]')
    expect(past).to_contain_text("Past connection")
    expect(past.locator("button")).to_have_count(0)
    action("towers").tap()
    expect(page.locator("#saved-towers li")).to_have_count(0)
    assert not errors, errors
    page.close()
    print("V6 named slot, mobile jobs, moves, room roster, layoff and former neighbours passed.")


def conversations(browser, url):
    # Intercept every external request. CI never reaches Workers AI.
    page = game_page(browser, viewport={"width": 320, "height": 590}, service_workers="block")
    calls, errors = [], []
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    endpoint = "https://floor-stories-voices-dev.erik-jansson-ux.workers.dev/v3/voice"

    def respond(route):
        req = route.request
        calls.append((req.url, req.method, req.post_data, req.headers.get("referer"), req.headers.get("cookie")))
        reply = dict(scene=req.post_data, topic=req.post_data.split(":")[0], source="gateway",
                     line="I know every chair.", wish="The little one by the window.")
        if len(calls) >= 2:
            reply.update(source="saved", line="I hear the clock.", wish="I can finally read in peace.")
        if len(calls) == 3:
            reply.update(line="An unexpected reply", action="buy")
        if len(calls) == 4:
            reply.update(line="What’s on your mind?", wish="What would make your day better?")
        route.fulfill(json=reply, headers={"Access-Control-Allow-Origin": "*"})

    page.route("https://**/*", respond)
    action = lambda key: page.locator(f'[data-action="{key}"]')
    page.goto(url)
    start_tower(page)
    action("lobby").click(timeout=20_000)
    action("pause").click()
    action("build-2").click()
    action("access").click()
    action("tab-2").click()
    page.locator(".resident").first.click()
    action("talk").click()
    expect(action("voice")).to_have_count(0)
    original = page.evaluate("JSON.stringify(localStorage)")
    page.goto(url + "gemma/")
    speaker = page.get_by_role("dialog", name="Alva Lind")
    ask = page.locator("#ask")
    expect(speaker).to_be_visible(timeout=20_000)
    expect(ask).to_be_focused()
    expect(ask).to_have_text("Ask more")
    expect(action("voice")).to_have_text("Ask more")
    expect(page.locator("#byline")).to_have_text("Solkajen · Floor 1")
    expect(page.locator("#situation")).to_contain_text("Noise")
    assert not calls
    assert speaker.evaluate("e => e.scrollWidth <= e.clientWidth")
    page.keyboard.press("p")
    page.keyboard.press("Enter")
    expect(page.locator("#answer")).to_contain_text("every chair")
    expect(page.locator("#opening")).to_contain_text("floor 1")
    expect(ask).to_have_text("Which one keeps you awake?")
    page.keyboard.press("Enter")
    expect(page.locator("#question")).to_contain_text("Which one")
    expect(page.locator("#follow")).to_contain_text("little one")
    expect(page.locator("#answer")).to_contain_text("every chair")
    expect(page.locator("#leave")).to_be_focused()
    expect(ask).to_be_hidden()
    assert speaker.evaluate("e => e.scrollWidth <= e.clientWidth")
    page.locator("#line-home").click()
    expect(ask).to_be_focused()
    expect(page.locator("#situation")).to_contain_text("soundproof")
    expect(page.locator("#follow")).to_be_empty()
    assert calls == [(endpoint, "POST", "chairs:0:0:0", None, None)], calls
    ask.click()
    expect(page.locator("#answer")).to_contain_text("clock")
    expect(page.locator("#line-home")).to_be_hidden()
    assert calls[1] == (endpoint, "POST", "clock:0:0:0", None, None)
    expect(speaker).not_to_contain_text("AI")
    expect(speaker).not_to_contain_text("Earlier")
    page.keyboard.press("Escape")
    expect(action("voice")).to_be_focused()

    action("connections").click()
    page.locator('[data-action^="introduce-"]').click()
    action("talk-back").click()
    action("voice").click()
    expect(page.locator("#opening")).to_contain_text("When I met")
    expect(page.locator("#answer")).to_contain_text("apologised")
    expect(page.locator("#answer")).not_to_contain_text("unexpected")
    assert len(calls) == 3 and calls[2][2] == "first:0:0:0", calls
    ask.click()
    expect(page.locator("#follow")).to_contain_text("How long")
    page.locator("#leave").click()
    # A recently heard hook stays out of rotation. The next local exchange makes no request.
    action("voice").click()
    expect(page.locator("#answer")).not_to_contain_text("clock")
    assert len(calls) == 3
    page.locator("#leave").click()
    action("voice").click()
    expect(page.locator("#answer")).to_contain_text("case so long")
    expect(page.locator("#answer")).not_to_contain_text("on your mind")
    expect(speaker).not_to_contain_text("Try again")
    assert len(calls) == 4 and calls[3][2] == "music:0:0:0", calls
    page.locator("#leave").click()
    action("access").click()
    expect(page.locator("#transfer")).to_be_hidden()
    assert page.evaluate("JSON.stringify(localStorage)") == original

    page.locator("#demo a").click()
    expect(page.locator("#rooms li")).to_have_count(2, timeout=20_000)
    expect(page.locator("#people li")).to_have_count(3)
    expect(page.locator("#demo")).to_be_hidden()
    action("tab-2").click()
    page.locator(".resident").first.click()
    action("talk").click()
    page.context.set_offline(True)
    action("voice").click()
    expect(page.locator("#opening")).to_contain_text("floor 1")
    expect(page.locator("#answer")).not_to_be_empty()
    expect(speaker).not_to_contain_text("offline")
    expect(ask).not_to_have_text("Ask more")
    ask.click()
    expect(page.locator("#follow")).not_to_be_empty()
    page.context.set_offline(False)
    assert len(calls) == 4 and not errors, (calls, errors)

    # Reproduce a cached older client sharing this origin with the pilot.
    page.goto(url + "gemma/")
    expect(speaker).to_be_visible(timeout=20_000)
    legacy = (Path(__file__).parents[1] / "tests" / "Simulation" / "tower-v2.txt").read_text().strip()
    page.evaluate("""file => {
        localStorage.removeItem('floor-stories.tower.v11')
        localStorage.removeItem('floor-stories.tower.v10')
        localStorage.removeItem('floor-stories.tower.v9')
        localStorage.removeItem('floor-stories.tower.v8')
        localStorage.removeItem('floor-stories.tower.v7')
        localStorage.removeItem('floor-stories.tower.v6')
        localStorage.removeItem('floor-stories.tower.v5')
        localStorage.removeItem('floor-stories.tower.v4')
        localStorage.removeItem('floor-stories.tower.v3')
        localStorage.setItem('floor-stories.tower.v1', file)
    }""", legacy)
    page.goto(url + "gemma/?torn=1")
    expect(page.locator("#numbers")).to_contain_text("Day 17", timeout=20_000)
    expect(page.locator("#people li")).to_have_count(22)
    expect(page.locator("#paper")).to_contain_text("Day 16")
    action("pause").click()
    page.goto(url + "gemma/")
    expect(speaker).to_be_visible(timeout=20_000)
    assert page.evaluate("localStorage.getItem('floor-stories.tower.v1')") == legacy
    assert page.evaluate("!!localStorage.getItem('floor-stories.tower.v11')")

    # The last pre-English build takes precedence over a stale V2 copy.
    recent = (Path(__file__).parents[1] / "tests" / "Simulation" / "tower-v3.txt").read_text().strip()
    page.evaluate("""file => {
        localStorage.removeItem('floor-stories.tower.v11')
        localStorage.removeItem('floor-stories.tower.v10')
        localStorage.removeItem('floor-stories.tower.v9')
        localStorage.removeItem('floor-stories.tower.v8')
        localStorage.removeItem('floor-stories.tower.v7')
        localStorage.removeItem('floor-stories.tower.v6')
        localStorage.removeItem('floor-stories.tower.v5')
        localStorage.removeItem('floor-stories.tower.v4')
        localStorage.setItem('floor-stories.tower.v3', file)
    }""", recent)
    page.goto(url + "en/gemma/?tower=1")
    expect(page.locator("#paper")).to_contain_text("Alva Lind and Inez Lund became friends.", timeout=20_000)
    expect(page.locator("#journal")).to_contain_text("Café opens on floor 1.")
    action("pause").click()
    action("tab-2").click()
    page.locator(".resident").first.click()
    action("memory").click()
    expect(page.locator("#selection")).to_contain_text("soundproof walls")
    action("memory").click()
    expect(page.locator("#selection")).to_contain_text("introduced me to Inez Lund")
    assert page.evaluate("localStorage.getItem('floor-stories.tower.v3')") == recent
    assert len(calls) == 4 and not errors, (calls, errors)
    page.close()
    print("Neighbour dialogue, isolation, follow-up, cached reply, invalid output and offline fallback passed.")


def proposals(browser, url):
    page = game_page(browser, viewport={"width": 320, "height": 568}, service_workers="block")
    errors, calls = [], []
    page.on("pageerror", lambda exc: errors.append(str(exc)))

    def respond(route):
        req = route.request
        calls.append((req.url, req.post_data, req.headers.get("referer")))
        story = dict(topic="pads", scene="pads:0:1", source="gateway", lean="back",
                     line="The chairs wake me up.", wish="The felt will wear away.")
        if len(calls) == 1:
            story["action"] = "buy"
        route.fulfill(json=story, headers={"Access-Control-Allow-Origin": "*"})

    page.route("https://**/*", respond)
    action = lambda key: page.locator(f'[data-action="{key}"]')
    page.goto(url + "en/gemma/?tower=1")
    start_tower(page, "Höjden")
    action("lobby").click(timeout=20_000)
    action("build-2").click()
    action("build-5").click()
    action("fit").click()
    expect(action("fit")).to_have_text("Zoom in to detailed view")
    for viewport in [(852, 393), (320, 568)]:
        page.set_viewport_size(dict(zip(["width", "height"], viewport)))
        expect(action("up")).to_have_count(0)
    page.keyboard.press("z")
    expect(action("fit")).to_have_text("Fit whole tower")
    page.keyboard.press("z")
    action("access").click()
    action("speed").click()
    action("speed").click()
    expect(page.locator("#hint")).to_contain_text("chairs", timeout=20_000)
    action("pause").click()
    action("tab-4").click()
    expect(page.locator("#selection")).to_contain_text("Alva")
    before = page.locator("#numbers").inner_text()
    expect(action("voice")).to_have_text("Debate")
    action("voice").click()
    expect(page.locator("#ask")).to_be_hidden()
    expect(page.locator("#answer")).to_contain_text("Reduce noise")
    page.locator("#leave").click()
    action("voice").click()
    expect(page.locator("#answer")).to_contain_text("wake me")
    expect(page.locator("#follow")).to_contain_text("wear away")
    expect(page.locator("#dialogue")).not_to_contain_text("AI")
    assert calls == [("https://floor-stories-voices-dev.erik-jansson-ux.workers.dev/v2/director", "pads:0:1", None)] * 2
    page.locator("#leave").click()
    expect(action("voice")).to_be_focused()
    action("case-1-1-1-a").click()
    expect(action("post-back")).to_be_focused()
    expect(page.locator("#numbers")).to_have_text(before)
    action("post-back").click()
    action("case-1-1-1-a").click()
    action("sign-case-1-1-1-a").click()
    expect(page.locator("#numbers")).to_contain_text("7,020 kr")
    expect(page.locator("#tower-desk")).to_contain_text("Felt pads")
    action("speed").click()
    action("speed").click()
    action("speed").click()
    expect(page.locator("#numbers")).to_contain_text("Day 2", timeout=45_000)
    action("pause").click()
    action("city").click()
    expect(page.locator("#tower-desk")).to_contain_text("Liv Falk")
    action("city-1-a").click()
    expect(page.locator("#selection")).to_contain_text("one idea")
    action("post-back").click()
    action("city-1-a").click()
    action("sign-city-1-a").click()
    expect(action("city")).to_have_count(0)
    expect(page.locator("#tower-desk")).to_contain_text("Next visit")
    page.keyboard.press("6")
    expect(page.locator("#selection")).to_contain_text("idea")
    action("plan-1").click()
    expect(page.locator("#selection")).to_contain_text("Laundry")
    expect(action("unlock-1")).to_have_count(0)
    action("plans-back").click()
    action("plan-0").click()
    action("unlock-0").click()
    action("to-catalogue").click()
    expect(page.locator("#selection")).to_contain_text("0 beds. Tomorrow")
    expect(action("build-7")).to_contain_text("3 new beds, 2600 kronor, 180 daily")
    action("build-7").click()
    expect(page.locator("#selection")).to_contain_text("3 beds. Tomorrow")
    expect(page.locator("#rooms")).to_contain_text("Hotel")
    page.reload()
    expect(page.locator("#rooms")).to_contain_text("Hotel", timeout=20_000)
    action("access").click()
    expect(action("fit")).to_have_text("Zoom in to detailed view")
    assert not errors, errors
    page.close()
    print("Fit, vote, controlled Director responses, research and hotel persistence passed.")


def open_house(browser, url):
    page = game_page(browser, viewport={"width": 320, "height": 568}, has_touch=True)
    calls, errors = [], []
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    page.route("https://**/*", lambda route: (calls.append(route.request.url), route.abort()))
    page.goto(url + "en/plans/gemma/?visit=1")
    action = lambda key: page.locator(f'[data-action="{key}"]')
    expect(page.locator("#demo")).to_contain_text("Open house", timeout=20_000)
    legacy = (Path(__file__).parents[1] / "tests" / "Simulation" / "tower-v4.txt").read_text().strip()
    page.evaluate("file => localStorage.setItem('floor-stories.tower.v4', file)", legacy)
    original = page.evaluate("JSON.stringify(localStorage)")
    expect(action("pause")).to_have_text("Resume")
    expect(action("fit")).to_have_text("Zoom in to detailed view")
    expect(page.locator("#panels button")).to_have_count(6)
    action("tab-2").tap()
    expect(page.locator(".resident")).to_have_count(102)
    expect(page.locator(".resident[aria-expanded=true]")).to_have_count(0)
    # Check the real roster across both the 24-name and 64-portrait boundaries.
    portraits = page.locator(".resident").evaluate_all("""rows => rows.map(row => {
        const face = row.querySelector('.portrait')
        const [x, y] = face.style.backgroundPosition.split(' ').map(p => Math.round(parseFloat(p) * 7 / 100))
        return [row.querySelector('strong').textContent, y * 8 + x, face.classList.contains('reverse')]
    })""")
    assert {tile for _, tile, _ in portraits[:64]} == set(range(64))
    assert len({(tile, flipped) for _, tile, flipped in portraits}) == 102
    assert [(name, tile) for name, tile, _ in portraits[8:12]] == [
        ("Malte Åberg", 11), ("Noor Ek", 10), ("Ebbe Ny", 9), ("Linn Lind", 12)]
    for first in ("Malte", "Noor", "Ebbe", "Linn"):
        tiles = [tile for name, tile, _ in portraits if name.startswith(first + " ")]
        assert len(set(tiles)) == len(tiles) == 4, (first, tiles)
    page.locator("#find-person").fill("floor 12")
    expect(page.locator(".resident:visible").first).to_contain_text("Floor 12")
    selected = page.locator(".resident:visible").first
    selected.tap()
    expect(selected).to_have_attribute("aria-expanded", "true")
    expect(page.locator("#profile")).to_be_visible()
    assert page.evaluate("""async () => {
        const image = new Image()
        image.src = './portraits.webp'
        await image.decode()
        return image.naturalWidth >= 800 && image.naturalWidth === image.naturalHeight
    }""")
    action("talk").tap()
    expect(action("voice")).to_be_visible()
    page.context.set_offline(True)
    action("voice").tap()
    expect(page.locator("#speaker")).to_have_text(selected.locator("strong").inner_text())
    face = selected.locator(".portrait")
    expect(page.locator("#dialogue .portrait")).to_have_attribute("style", face.get_attribute("style"))
    expect(page.locator("#dialogue .portrait")).to_have_class(face.get_attribute("class"))
    page.locator("#leave").tap()
    page.context.set_offline(False)
    action("talk-back").tap()
    selected.tap()
    expect(page.locator("#profile")).to_be_hidden()
    page.locator("#find-person").fill("")
    page.locator(".resident").nth(7).tap()
    expect(page.locator("#residents li").nth(7).locator("#profile")).to_be_visible()
    action("tab-4").tap()
    for w, h in [(852, 393), (320, 568)]:
        page.set_viewport_size({"width": w, "height": h})
        expect(action("up")).to_have_count(0)
        action("fit").tap()
        expect(action("up")).to_be_visible()
        page.keyboard.press("z")
        expect(action("fit")).to_have_text("Zoom in to detailed view")
    action("access").tap()
    expect(page.locator("#rooms button")).to_have_count(24)
    expect(page.locator("#rooms")).to_contain_text("Floor 12")
    expect(page.locator("#tower-desk")).to_contain_text("morning crush")
    expect(page.locator("#lifts")).to_contain_text("sky lobby")
    page.locator('[data-action^="case-"][data-action$="-a"]').tap()
    page.locator('[data-action^="sign-case-"]').tap()
    expect(page.locator("#tower-desk")).to_contain_text("Trial shifts")
    expect(page.locator("#transfer")).to_be_hidden()
    offline = browser.browser_type.name == "chromium"
    if offline:
        page.wait_for_function("!!navigator.serviceWorker.controller")
        page.context.set_offline(True)
    page.reload()
    expect(page.locator('[data-action^="case-"]')).to_have_count(2, timeout=20_000)
    if offline:
        page.context.set_offline(False)
    assert page.evaluate("JSON.stringify(localStorage)") == original
    page.locator("#demo a").tap()
    expect(page.locator("#stage")).to_be_visible(timeout=20_000)
    expect(page.locator("#demo")).to_be_hidden()
    action("pause").tap()
    action("access").tap()
    expect(page.locator("#rooms button")).to_have_count(4)
    expect(page.locator('[data-room="room-4"]')).to_contain_text("Café")
    expect(page.locator("#numbers")).to_contain_text("Day 1")
    assert page.evaluate("localStorage.getItem('floor-stories.mode')") == "text"
    page.reload()
    expect(page.locator("#stage")).to_be_visible(timeout=20_000)
    expect(page.locator("#numbers")).to_contain_text("Day 1")
    expect(page.locator("#rooms button")).to_have_count(4, timeout=20_000)
    expect(page.locator('[data-room="room-5"]')).to_contain_text("Vacant")
    assert page.evaluate("localStorage.getItem('floor-stories.tower.v4')") == legacy
    assert page.evaluate("!!localStorage.getItem('floor-stories.tower.v11')")
    assert not calls and not errors, (calls, errors)
    page.close()
    print("Open house, adaptive zoom, demo isolation and V4 upgrade passed.")


def rush_report(browser, url):
    page = game_page(browser, viewport={"width": 393, "height": 852}, is_mobile=True,
                     has_touch=True, reduced_motion="reduce", service_workers="block")
    errors = []
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    legacy = (Path(__file__).parents[1] / "tests/Simulation/tower-v10.txt").read_text().strip()
    key = "floor-stories.tower.v10.12345678-1234-1234-1234-123456789abc"
    page.add_init_script(f"""if (!localStorage.getItem('{key}')) {{
        localStorage.setItem('{key}', '{legacy}')
        localStorage.setItem('{key}.pins', '1')
        localStorage.setItem('floor-stories.current.v10', '{key}')
    }}""")
    page.goto(url + "en/plans/gemma/?visit=1&rush=1")
    find = page.locator
    action = lambda key: find(f'[data-action="{key}"]')
    expect(find("#comparison")).to_be_visible(timeout=20_000)
    expect(find("#departures")).to_have_value("2")
    expect(find("#journey-pair")).to_contain_text("Day 55")
    expect(find("#journey-pair")).to_contain_text("Day 56")
    for fragment in ("Express from 4", "Express from 6", "First lift", "Changing lifts", "Slowest", "lift boardings", "transfers"):
        expect(find("#journey-days")).to_contain_text(fragment)
    expect(find("#traveller-name")).to_contain_text("longer")
    if os.getenv("GITHUB_EVENT_NAME") == "pull_request" and browser.browser_type.name == "chromium":
        page.screenshot(path=str(root / "review/journeys.png"))
    for w, h in ((844, 390), (320, 568)):
        page.set_viewport_size({"width": w, "height": h})
        assert find("#traffic").evaluate("el => el.scrollWidth <= el.clientWidth + 1")
    find("#departures").select_option("3")
    expect(find("#journey-status")).to_contain_text("in progress")
    find('[aria-controls="timetable"]').tap()
    find("#period-2").select_option("4")
    expect(find("#period-2")).to_have_value("4")
    find("#periods button").nth(2).tap()
    expect(find("#departures")).to_be_focused()
    expect(find("#departures")).to_have_value("2")
    link = find("#traveller")
    person = link.get_attribute("value")
    page.keyboard.press("Tab")
    expect(link).to_be_focused()
    page.keyboard.press("Enter")
    selected = find(f'.resident[data-person="{person}"]')
    expect(selected).to_be_focused()
    expect(selected).to_have_attribute("aria-expanded", "true")
    expect(find("#profile")).to_be_visible()
    action("access").tap()
    action("tab-1").tap()
    find('[aria-controls="journeys"]').click()
    find("#departures").select_option("2")
    expect(find("#journey-change")).to_contain_text("Door to door")
    assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
    updated = key.replace("v10", "v11")
    assert not page.evaluate("key => localStorage.getItem(key)", updated)
    page.goto(url + "en/plans/gemma/?tower=1")
    expect(action("towers")).to_contain_text("Söderport", timeout=20_000)
    action("tab-2").tap()
    expect(find("#pinned button")).to_have_text("Alva Lind")
    assert page.evaluate("key => !!localStorage.getItem(key)", updated)
    assert page.evaluate("key => localStorage.getItem(key)", key) == legacy
    assert not errors, errors
    page.close()
    print("Transfer priority, journey comparison, traveller keyboard link, text view and V10 upgrade passed.")


def neighbourhood(browser, url):
    page = game_page(browser, viewport={"width": 393, "height": 852}, is_mobile=True,
                     has_touch=True, reduced_motion="reduce", service_workers="block")
    errors, calls = [], []
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    page.route("https://**/*", lambda route: (calls.append(route.request.url), route.abort()))
    page.goto(url + "en/plans/gemma/?visit=1")
    find = page.locator
    action = lambda key: find(f'[data-action="{key}"]')
    switch = lambda key: find(f'#directory-nav [aria-controls="{key}"]')
    expect(action("tab-stats")).to_be_visible(timeout=20_000)
    def fits():
        assert find("#directory, #tower-pages, #traffic").evaluate_all("els => els.every(el => el.scrollWidth <= el.clientWidth + 1)")
        assert page.evaluate("document.documentElement.scrollWidth <= innerWidth")
        # A wrapping banner can change the stage height independently of
        # window.resize. A stretched picture puts the tabs behind the list.
        if find("#city").is_visible():
            page.wait_for_function("""() => {
                const c = document.querySelector('#city')
                return Math.abs(c.width / c.clientWidth * c.clientHeight - c.height) < 2
            }""", timeout=3000)
    def review(name):
        # Only the disposable example, only in a pull request artifact.
        if os.getenv("GITHUB_EVENT_NAME") == "pull_request" and browser.browser_type.name == "chromium":
            page.screenshot(path=str(root / "review" / (name + ".png")))
    action("tab-2").tap()
    expect(find(".resident .mood")).to_have_count(102)
    total = sum(int(n.strip("%")) for n in find(".resident .mood").all_text_contents())
    review("people")
    find(".resident").first.tap()
    find("#pin-person").tap()
    find(".resident").first.tap()
    find("#pinned button").tap()
    expect(find(".resident").first).to_be_focused()
    fits()
    review("pinned")
    action("tab-stats").tap()
    expect(action("tab-4")).to_have_attribute("aria-pressed", "true")
    expect(switch("overview")).to_have_count(0)
    expect(find('#tower-nav [aria-controls="overview"]')).to_be_focused()
    expect(find("#average")).to_have_text(f"{(total + 51) // 102}%")
    expect(find("#sample")).to_contain_text("102 people")
    expect(find("#travel")).to_contain_text("Average wait")
    expect(find("#takings")).to_contain_text("Hotel check-ins")
    fits()
    review("overview")
    find("#check-in").tap()
    expect(find("#find-person")).to_have_value("unhappy")
    row = find(".resident:visible").first
    row.tap()
    expect(find("#concern")).to_be_visible()
    issue = find("#concern p").inner_text()
    assert "min" in issue or "happiness" in issue
    review("concern")
    action("talk").tap()
    action("voice").tap()
    expect(find("#situation")).to_have_text(issue)
    expect(find("#answer")).not_to_be_empty()
    find("#ask").tap()
    expect(find("#follow")).not_to_be_empty()
    review("listening")
    find("#leave").tap()
    action("talk-back").tap()
    action("tab-stats").tap()
    find('[aria-controls="tower-desk"]').tap()
    expect(find("#desk-heading")).to_be_visible()
    review("desk")
    action("tab-1").tap()
    expect(find("#queues")).to_be_visible()
    first = find("#calls button").first
    first.tap()
    expect(first).to_have_text("Cancel")
    expect(find("#dispatch-hint")).to_contain_text("Next suitable car")
    review("queues")
    first.tap()
    expect(first).to_have_text("Send next")
    find('[aria-controls="timetable"]').tap()
    find("#period-0").select_option("1")
    find("#period-2").select_option("2")
    expect(find("#period-0")).to_have_value("1")
    review("timetable")
    find('[aria-controls="equipment"]').tap()
    find("#junction").select_option("5")
    expect(find("#routes")).to_contain_text("floor 5")
    review("zones")
    find("#junction").select_option("4")
    action("tab-2").tap()
    switch("places").tap()
    expect(find(".place-row")).to_have_count(15)
    expect(find(".place-row svg")).to_have_count(15)
    assert len(set(find(".place-row svg path").evaluate_all("paths => paths.map(p => p.getAttribute('d'))"))) == 15
    review("places")
    find("#find-place").fill("hotel")
    hotel = find(".place-row:visible").first
    hotel.tap()
    expect(find(".place-card:visible")).to_contain_text("All hotels")
    expect(find(".place-card:visible")).to_contain_text("Tomorrow")
    expect(find(".place-card:visible")).to_contain_text("The forecast includes")
    fits()
    hotel.tap()
    find("#find-place").fill("cafe")
    expect(find(".place-row:visible")).to_have_count(2)
    for row in find(".place-row:visible .performance").all_text_contents():
        assert int(row.split()[0]) * 21 == int(row.split()[3].replace(",", "")), row
    find("#find-place").fill("floor 5")
    firm = find(".place-row:visible")
    expect(firm).to_have_count(1)
    expect(firm).to_contain_text("Both wings")
    expect(firm).to_contain_text("14/16 desks")
    title = firm.locator("strong").inner_text()
    firm.tap()
    expect(find(".place-card:visible .quote")).to_contain_text("both")
    lead = find(".place-lead:visible")
    manager = lead.inner_text().split(" · ")[-1]
    expect(lead).to_contain_text("Manager")
    review("firm")
    lead.tap()
    person = find('.resident[aria-expanded="true"]')
    expect(person).to_be_focused()
    expect(person).to_contain_text(manager)
    expect(person).to_contain_text(title)
    expect(find("#workplaces")).to_contain_text("Manager")
    fits()
    review("manager")
    find("#workplaces button").first.tap()
    expect(find('.place-row[aria-expanded="true"]')).to_be_focused()
    door = find(".place-card:visible .pair button").first
    door.tap()
    sign = find('[data-action^="place-"]')
    expect(sign).to_be_focused()
    expect(sign).to_contain_text(title)
    review("door")
    page.keyboard.press("Enter")
    expect(find('.place-row[aria-expanded="true"]')).to_contain_text(title)
    for w, h in [(852, 393), (320, 568)]:
        page.set_viewport_size({"width": w, "height": h})
        fits()
        action("tab-4").tap()
        find('[aria-controls="overview"]').tap()
        fits()
        action("tab-2").tap()
        switch("places").tap()
    review("small")
    action("access").tap()
    find("#find-place").fill("library")
    library = find(".place-row:visible")
    expect(library).to_have_count(1)
    library.focus()
    page.keyboard.press("Enter")
    expect(find(".place-lead:visible")).to_contain_text("Volunteer host")
    fits()
    page.keyboard.press("Escape")
    expect(switch("neighbours")).to_be_focused()
    find("#find-person").fill(title)
    expect(find(".resident:visible")).to_have_count(14)
    switch("places").tap()
    find("#find-place").fill("")
    proposal = find(".place-row").filter(has_text="Proposal")
    proposal.click()
    find(".place-card:visible .proposal").click()
    expect(action("tab-4")).to_have_attribute("aria-pressed", "true")
    expect(find("#tower-desk")).to_contain_text("The morning crush")
    assert not calls and not errors, (calls, errors)
    page.close()
    print("Workplaces, manager and room links, till receipts, mood, overview and text mode passed.")

    # A previous browser build selected a named tower, alongside another
    # valid save in the default slot. Only the selected one should upgrade.
    page = game_page(browser, viewport={"width": 320, "height": 568}, service_workers="block")
    page.on("pageerror", lambda exc: errors.append(str(exc)))
    folder = Path(__file__).resolve().parents[1] / "tests/Simulation"
    legacy = (folder / "tower-v8.txt").read_text().strip()
    other = (folder / "tower-v7.txt").read_text().strip()
    key = "floor-stories.tower.v8.12345678-1234-1234-1234-123456789abc"
    page.add_init_script(f"""if (!localStorage.getItem('{key}')) {{
        localStorage.setItem('floor-stories.tower.v7', '{other}')
        localStorage.setItem('{key}', '{legacy}')
        localStorage.setItem('floor-stories.current.v8', '{key}')
        localStorage.setItem('floor-stories.mode', 'text')
    }}""")
    find = page.locator
    page.goto(url + "en/plans/gemma/?tower=1")
    action("pause").click(timeout=20_000)
    expect(find("#rooms")).to_contain_text("A cat asleep")
    expect(find("#rooms")).to_contain_text("A shared table")
    action("tab-2").click()
    expect(find(".resident")).to_have_count(23)
    switch("places").click()
    names = find(".place-row strong").all_text_contents()
    assert names == ["Café Copper", "Fjord Studio"], names
    assert page.evaluate("key => !!localStorage.getItem(key)", key.replace("v8", "v11"))
    assert not page.evaluate("localStorage.getItem('floor-stories.tower.v11')")
    page.reload()
    action("tab-2").click(timeout=20_000)
    switch("places").click()
    assert find(".place-row strong").all_text_contents() == names
    assert page.evaluate("key => localStorage.getItem(key)", key) == legacy
    assert not errors, errors
    page.close()
    print("V8 named tower, accessible interiors, upgraded identities and original saves passed.")


if __name__ == "__main__":
    root = Path(sys.argv[1]).resolve()
    if not (root / "index.html").is_file():
        sys.exit("Pass the published wwwroot directory.")
    # Serve under a subpath so accidental root-relative assets fail the test.
    serve = partial(StaticHost, directory=str(root.parent))
    with GameServer(("127.0.0.1", 0), serve) as server, sync_playwright() as p:
        threading.Thread(target=server.serve_forever, daemon=True).start()
        for name in sys.argv[2:] or ["chromium"]:
            if name not in ("chromium", "webkit"):
                sys.exit("Choose chromium or webkit")
            print("Playing in", name, flush=True)
            with getattr(p, name).launch(executable_path=os.getenv(name.upper() + "_PATH")) as browser:
                runtime_recovery(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                neighbourhood(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                rush_report(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                community(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                lantern_night(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                open_house(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                proposals(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                conversations(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/")
                play(browser, f"http://127.0.0.1:{server.server_port}/{root.name}/en/")
        server.shutdown()
