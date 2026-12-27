import { action, type KeyDownEvent, SingletonAction } from "@elgato/streamdeck";
import { gammaNut } from "../gammanut.js";

@action({ UUID: "io.github.the-mouser.gammanut.back" })
export class SwitchBackAction extends SingletonAction {
	override async onKeyDown(ev: KeyDownEvent): Promise<void> {
		if (!gammaNut.send("BACK")) await ev.action.showAlert();
	}
}

@action({ UUID: "io.github.the-mouser.gammanut.next" })
export class NextProfileAction extends SingletonAction {
	override async onKeyDown(ev: KeyDownEvent): Promise<void> {
		if (!gammaNut.send("NEXT")) await ev.action.showAlert();
	}
}
