import streamDeck, {
	action,
	type DidReceiveSettingsEvent,
	type KeyAction,
	type KeyDownEvent,
	SingletonAction,
	type WillAppearEvent
} from "@elgato/streamdeck";
import { gammaNut } from "../gammanut.js";
import { keyTitle } from "../key-text.js";

type Settings = {
	/** The profile's slot in GammaNut, 0 for the NVIDIA defaults, or undefined until one is chosen. */
	slot?: number;
};

/** A key for one profile. It follows every change in GammaNut: icon, text, and which profile is active. */
@action({ UUID: "io.github.the-mouser.gammanut.profile" })
export class ProfileAction extends SingletonAction<Settings> {
	constructor() {
		super();
		gammaNut.on("change", () => {
			for (const key of this.actions) {
				if (key.isKey()) void key.getSettings().then((settings) => show(key, settings));
			}
			sendProfiles();
		});
	}

	override async onWillAppear(ev: WillAppearEvent<Settings>): Promise<void> {
		if (ev.action.isKey()) await show(ev.action, ev.payload.settings);
	}

	override async onDidReceiveSettings(ev: DidReceiveSettingsEvent<Settings>): Promise<void> {
		if (ev.action.isKey()) await show(ev.action, ev.payload.settings);
	}

	/** The settings panel has opened and wants the list. */
	override onSendToPlugin(): void {
		sendProfiles();
	}

	override async onKeyDown(ev: KeyDownEvent<Settings>): Promise<void> {
		const { slot } = ev.payload.settings;
		const { state } = gammaNut;
		const exists = state?.profiles.some((profile) => profile.slot === slot);
		if (slot === undefined || !exists || !gammaNut.send(state?.active === slot ? "BACK" : `SWITCH ${slot}`)) {
			await ev.action.showAlert();
		}
	}
}

async function show(key: KeyAction<Settings>, { slot }: Settings): Promise<void> {
	const { state } = gammaNut;
	const profile = state?.profiles.find((p) => p.slot === slot);
	const title = !state
		? "GammaNut\nis off"
		: profile
			? keyTitle(profile.text)
			: slot === undefined
				? "Choose a\nprofile"
				: "Deleted\nprofile";
	// Without an image, the key goes back to the plain one in the manifest.
	await key.setImage(profile && `data:image/png;base64,${profile.image}`);
	await key.setTitle(title);
}

function sendProfiles(): void {
	const { state } = gammaNut;
	void streamDeck.ui.sendToPropertyInspector({
		running: state !== undefined,
		profiles: state?.profiles.map(({ slot, name }) => ({ slot, name })) ?? []
	});
}
