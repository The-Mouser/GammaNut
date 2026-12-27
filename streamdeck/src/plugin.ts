import streamDeck from "@elgato/streamdeck";
import { NextProfileAction, SwitchBackAction } from "./actions/commands.js";
import { ProfileAction } from "./actions/profile.js";
import { gammaNut } from "./gammanut.js";

streamDeck.actions.registerAction(new ProfileAction());
streamDeck.actions.registerAction(new SwitchBackAction());
streamDeck.actions.registerAction(new NextProfileAction());

await streamDeck.connect();
gammaNut.connect();
