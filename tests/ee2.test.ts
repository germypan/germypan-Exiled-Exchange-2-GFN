import { expect, it } from "vitest";
import { readFileSync, writeFileSync } from "node:fs";
import { init } from "@/assets/data";
import { parseClipboard } from "@/parser";
import { setupTests } from "@specs/vitest.setup";
import { NormalItem, RareItem, UniqueItem, UncutSkillGem, RareMap, RareMapFakeAllProps, Map8Mod, RareWithImplicit, WandRareItem, HighDamageRareItem, ArmourHighValueRareItem } from "./items";

const sample = { rawText: readFileSync(process.env.GFN_DATA! + "/sample.txt", "utf-8") };
const cases = { sample, NormalItem, RareItem, UniqueItem, UncutSkillGem, RareMap, RareMapFakeAllProps, Map8Mod, RareWithImplicit, WandRareItem, HighDamageRareItem, ArmourHighValueRareItem };
it("EE2: bridge loopback", async () => {
    const path = process.env.GFN_DATA!;
    const fixtures = Object.fromEntries(Object.entries(cases).map(([k, v]) => [k, v.rawText]));
    if (process.env.GFN_STAGE === "export") {
        writeFileSync(path + "/input.json", JSON.stringify(fixtures));
        return;
    }
    const received = JSON.parse(readFileSync(path + "/output.json", "utf8"));
    expect(Object.keys(received)).toEqual(Object.keys(fixtures));
    setupTests();
    await init("en");
    for (const [name, text] of Object.entries(fixtures)) {
        const original = parseClipboard(text.replaceAll("\r\n", "\n"));
        const result = parseClipboard(received[name]);
        expect(original.isOk(), name).toBe(true);
        expect(result.isOk(), name).toBe(true);
        expect(result._unsafeUnwrap(), name).toEqual(original._unsafeUnwrap());
    }
});
import { createPresets } from "@/web/price-check/filters/create-presets";
import { createTradeRequest } from "@/web/price-check/trade/pathofexile-trade";
import { apiToSatisfySearch } from "@/web/price-check/trade/common";

// Build the reference requests inside the pinned renderer, outside OrbScope's bundle.
it("EE2: item trade requests", async () => {
    if (process.env.GFN_STAGE !== "export") return;
    setupTests();
    await init("en");
    const reference = [];
    for (const [name, fixture] of Object.entries(cases)) {
        if (name === "sample") continue;
        const text = fixture.rawText.replaceAll("\r\n", "\n");
        for (const all of [false, true]) {
            const item = parseClipboard(text)._unsafeUnwrap();
            const { presets, active } = createPresets(item, {
                league: "Standard", currency: null, listingType: "securable",
                collapseListings: "api", activateStockFilter: false,
                useEn: true, searchStatRange: 10, defaultAllSelected: all,
            });
            for (const { id, filters, stats } of presets) {
                if (apiToSatisfySearch(item, stats, filters) === "bulk") continue;
                reference.push({ name, text, all, id, active, body: createTradeRequest(filters, stats, item) });
            }
        }
    }
    writeFileSync(process.env.GFN_DATA! + "/reference.json", JSON.stringify(reference));
});
