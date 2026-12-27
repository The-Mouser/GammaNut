import assert from "node:assert/strict";
import { test } from "node:test";
import { keyImage, keyTitle } from "../src/key-image.ts";
import { parseState } from "../src/protocol.ts";

test("reads the profiles that GammaNut reports", () => {
	const state = parseState("STATE\t1\t2\t2\tNight raid\t0,60,100\t5\tDay\t0,100/0,90/0,80");
	assert.equal(state.active, 2);
	assert.deepEqual(
		state.profiles.map((p) => [p.slot, p.name, p.curves.length]),
		[
			[0, "NVIDIA defaults", 1],
			[2, "Night raid", 1],
			[5, "Day", 3]
		]
	);
});

test("ignores lines it does not know", () => {
	for (const line of ["", "HELLO", "STATE\t2\t0", "STATE\t1\t1\t1\tName", "STATE\t1\t1\t1\tName\t0,<svg>", "STATE\t1\t1\t1\tName\t0,101"]) {
		assert.equal(parseState(line), undefined, line);
	}
});

test("frames only the active profile and greys out keys while GammaNut is off", () => {
	const profile = { slot: 1, name: "Day", curves: [[0, 50, 100]] };
	const frame = encodeURIComponent('width="136"');
	const green = encodeURIComponent('stroke="#76b900"');
	assert.ok(keyImage(profile, true, true).includes(frame));
	assert.ok(!keyImage(profile, false, true).includes(frame));
	assert.ok(keyImage(profile, false, true).includes(green));
	assert.ok(!keyImage(profile, false, false).includes(green));
});

test("fits a name on two short lines", () => {
	assert.equal(keyTitle("Night raid"), "Night raid");
	assert.equal(keyTitle("Dark interior rooms and caves"), "Dark\ninterior");
	assert.equal(keyTitle("Supercalifragilistic"), "Supercalif\u2026");
});
