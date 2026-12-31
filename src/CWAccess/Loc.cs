using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace CWAccess
{
    /// <summary>
    /// The mod's own texts. English is built in. Translations are language files in CWAccess\Languages (code.txt,
    /// lines "key = text", see LanguageFile); the setting Language picks one ("auto" follows Windows / the game's
    /// system language). A player's own CWAccess\strings.txt replaces single texts on top of that.
    /// A translation whose {0} {1} placeholders differ from the English text is ignored (English is used).
    /// </summary>
    internal static class Loc
    {
        private static readonly Dictionary<string, string> texts = new Dictionary<string, string>
        {
            ["mod_loaded"] = "Chainsaw Warrior Access loaded. Press F1 for keys.",
            ["mod_patches_failed"] = "Some features of the mod could not start. CWAccess.log in the CWAccess folder says which.",
            ["speech_using"] = "Speech through {0}.",
            ["speech_backend_nvda"] = "NVDA",
            ["speech_backend_helper"] = "JAWS or the Windows voice",
            ["speech_backend_jaws"] = "JAWS",
            ["speech_backend_sapi"] = "the Windows voice",
            ["speech_backend_none"] = "nothing: no voice was found",
            ["lang_reloaded"] = "Language file reloaded: {0}.",
            ["dump_done"] = "Screen written to the log.",
            ["and"] = "and",

            // Roles and states
            ["role_button"] = "{0}, button",
            ["role_checkbox"] = "{0}, {1}",
            ["role_radio"] = "{0}, {1}",
            ["role_slider"] = "{0}, slider, {1} percent",
            ["role_number"] = "{0}, {1}",
            ["state_on"] = "on",
            ["state_off"] = "off",
            ["state_unavailable"] = "unavailable",
            ["state_selected"] = "selected",
            ["state_not_selected"] = "not selected",
            ["nothing_here"] = "Nothing here.",
            ["edge_top"] = "Top.",
            ["edge_bottom"] = "Bottom.",
            ["no_back"] = "No way back from here.",
            ["no_item_letter"] = "Nothing starting with {0}.",
            ["wait_fade"] = "One moment, the screen is changing.",
            ["key_failed"] = "That did not work. CWAccess.log in the CWAccess folder says why.",

            // Screens
            ["screen_GTNSplash"] = "Splash screen. Press any key to continue.",
            ["screen_MainMenu"] = "Main menu",
            ["screen_Difficulty"] = "Choose difficulty",
            ["screen_LoadScreen"] = "Load game",
            ["screen_About"] = "About",
            ["screen_Options"] = "Options",
            ["screen_Credits"] = "Credits",
            ["screen_Help"] = "Help",
            ["screen_Achievement"] = "Achievements and best scores",
            ["screen_LoadScene"] = "Loading",
            ["screen_SteamError"] = "Steam error",
            ["screen_SteamError_hint"] = "The game could not reach Steam. Make sure Steam is running and you are signed in, then start the game again from Steam.",
            ["screen_SteamError_quit"] = "Close the game",
            ["screen_MotionComic"] = "Intro comic",
            ["screen_board"] = "Game board",
            ["screen_Equipment"] = "Equipment cards",
            ["screen_EquipmentSelection"] = "Choose a card",
            ["screen_Pause"] = "Paused",
            ["screen_CardSelect"] = "Choose an enemy",
            ["screen_EndGame"] = "Game finished",
            ["end_score_final"] = "Final score: {0}. The screen shows {1}, the score before the end of game changes: {2}.",
            ["end_score_time"] = "time bonus plus {0}",
            ["end_score_wounds"] = "wounds lost minus {0}",
            ["end_score_venom"] = "venom minus {0}",
            ["end_score_radiation"] = "radiation minus {0}",
            ["end_score_zero"] = "The score cannot go below 0.",
            ["screen_Confirm"] = "Question",
            ["comic_intro"] = "The story is told in pictures, described here. Wait for each scene to finish, then press Enter on Next, or Escape to skip the comic. The first item of the list repeats the description.",
            ["comic_intro_plain"] = "The story is told in pictures, which are not described: the setting to describe them is off. Wait for each scene to finish, then press Enter on Next, or Escape to skip the comic.",
            ["comic_scene_done"] = "Scene {0} finished. Next scene available.",
            ["comic_last_done"] = "Scene 5 finished. Press Enter on Continue to start the game.",
            ["comic_scene_title"] = "Scene {0} of 5: {1}",
            ["comic_scene_1"] = "A ruined, futuristic New York under a sky full of smoke. In a dim room a battle-scarred veteran, our hero, sits slumped in a chair with a drink, watching a news report on a big wall screen. An officer in a peaked cap and dark green uniform steps through the door. Officer: Sir, the Colonel sent me. Hero: I'm not interested. Officer: He says you owe him a big favour. Hero, to himself: You don't have to remind me, not after all these years.",
            ["comic_scene_2"] = "The hero remembers, in cold green flashback pictures. Closing months of the war. Enemy territory. Something went badly wrong. A soldier is blown off his feet by an explosion. I'd been injured before, but this time... A torn body lies on an operating table among machines. They rebuilt me. Made me... more than a man. A cybernetic body, wired and bolted. Took away my fear, just cut it out. Sent me back again and again... after all those impossible missions, I don't want to know. Back in the room, the officer: Stow it soldier! Where's Miller?",
            ["comic_scene_3"] = "A command room full of machinery; the wall screen still shows the news. The Colonel, an older officer in desert camouflage and a cap, waits by a round armoured door. Colonel: Come on in soldier, long time no see! The hero's silhouette fills the doorway. Colonel: Ever heard of something called spatial warping? Hero: No, never. Colonel: Me neither, 'til yesterday. It's a state of physics. A gap opens up to... somewhere. A green, swirling vortex fills the screen. Colonel: Last night a major spatial warp appeared in downtown New York. We sent in a squad. Result: a dozen corpses. A soldier fires into green mist as tentacles reach for him. Corpse-like creatures, bizarre shape changers and rats everywhere! A soldier is torn apart in a spray of blood while a grinning, skinless ghoul looks on. We haven't recovered the bodies. OK, that's that. You've got some people to meet. Come on!",
            ["comic_scene_4"] = "The Colonel introduces two men: a doctor in a white high-collared coat, dark glasses and swept-back orange hair, and a captain with his arm in a sling. Colonel: Meet our expert Doctor Marx, and Captain Johnson, who led the second squad. Johnson: Glad you could make it, sir. Colonel: Get kitted out while these guys brief you. Johnson: Do you believe in ghosts, soldier? Marx: What you call ghosts are beings from other dimensions, linking to ours through spatial warping! Such occurrences rarely let through more than one or two. Conditions here aren't suited to them and they soon die. On a map of Manhattan a red target closes in on the island. Marx: This time, they've come in force, directed by a greater power which provides energy and intelligence. The first squad reported facing a monstrous shadowy figure, a giant being of pure Darkness. The screen shows a towering shape of green and black smoke with glowing eyes and fangs. Johnson: This Darkness is emitting so much power, the whole of Manhattan will soon be swallowed into the warp. Marx: The really bad news is that this will happen in a little over an hour's time! A red countdown on the screen: 60 minutes, 44 seconds... 43...",
            ["comic_scene_5"] = "While the two men talk, the hero gears up, panel by panel: a heavy pistol, a pump shotgun, a belt of shells. Johnson: When Washington got wind of this they wheeled in the big guns and set all this up. In a panic, they ordered the first raid, with the results you saw. Marx: After that they let us experts have our own way. Johnson: The boffins called in an air-strike, but as the jets were banking over Long Island we had to abort. Marx: Sensors indicate a very powerful radioactive source. One hit and... A radiation sign among skulls. Marx: Next, nerve gas was dropped. Captain Johnson led the second team in... Green gas over fallen soldiers. Johnson, his face bandaged: Ten men lost! I was lucky. I'll heal. A hand arms a grenade. The Colonel stands before a dark skyscraper with a few lit windows. Colonel: You're the only one who can stop Darkness now. We all trust you to do your very best. It'll be dark in about half an hour. Remember, you only have sixty minutes to save New York! A clock reads 60:00 beside a blood-spattered chainsaw.",

            // Named objects without a caption
            ["obj_Button_Pause"] = "Pause menu",
            ["obj_Button_Equipment"] = "Equipment",
            ["obj_Button_Options"] = "Options",
            ["obj_Button_Achievements"] = "Achievements and best scores",
            ["obj_Button_Twitter"] = "Twitter, opens a web page",
            ["obj_Button_Facebook"] = "Facebook, opens a web page",
            ["obj_Button_Chainsaw_Warrior_LOTN"] = "Chainsaw Warrior: Lords of the Night on Steam, opens a web page",
            ["obj_Button_ArrowLeft"] = "Previous card",
            ["obj_Button_ArrowRight"] = "Next card",

            // Board
            ["item_message"] = "Message: {0}",
            ["item_turn_card"] = "Turn over the card. {0}",
            ["item_action"] = "{0}: {1}",
            ["item_card"] = "Card: {0}",
            ["item_equipment_screen"] = "Equipment cards screen",
            ["item_pause"] = "Pause menu",
            ["hint_turn_card"] = "Press F or Enter to turn over the card.",
            ["choice_turn_card"] = "F turn over the card",
            ["choices"] = "Choices: {0}.",
            ["no_choices"] = "No choices right now.",
            ["no_action"] = "No choice {0}.",
            ["cannot_turn"] = "The card cannot be turned now.",
            ["no_dice_yet"] = "No dice rolled yet.",
            ["no_message"] = "No message.",
            ["not_in_game"] = "Not in a game.",
            ["hint_continue"] = "Press Continue to confirm.",

            // Cards
            ["card_room"] = "Room: {0}",
            ["room_Corridor"] = "Corridor",
            ["room_Stairs"] = "Stairs",
            ["room_Room"] = "Room",
            ["room_Balcony"] = "Balcony",
            ["room_Elevator"] = "Elevator",
            ["room_Wandering Zombie"] = "Wandering zombie",
            ["category_C"] = "Clothing",
            ["category_D"] = "Device",
            ["category_G"] = "Gun",
            ["category_H"] = "Hand-to-hand weapon",
            ["category_W"] = "Heavy weapon",
            ["category_S"] = "Special",
            ["card_room_unknown"] = "unknown room",
            ["card_face_down"] = "The card is face down.",
            ["card_warning"] = "{0} warning: use it before you turn over the card",
            ["card_none"] = "No card.",
            ["card_enemy"] = "{0}, {1}",
            ["card_enemy_plain"] = "{0}, enemy",
            ["card_enemy_short"] = "{0}, hand-to-hand {1}",
            ["card_trap"] = "Trap: {0}",
            ["card_trap_short"] = "Trap: {0}",
            ["card_rating"] = "Hand-to-hand rating {0}",
            ["card_can_escape"] = "You can escape from it after the first round of the fight",
            ["card_no_escape"] = "No escape",
            ["card_enemies_left"] = "{0} enemies here",
            ["card_also_here"] = "Also here: {0}",
            ["card_round"] = "Combat round {0}",
            ["card_class_Empty"] = "Empty room",
            ["card_class_Clear"] = "Clear",
            ["card_class_FirstAid"] = "First aid",
            ["card_class_Dump"] = "Dump",
            ["card_class_Secret"] = "Secret passage",
            ["card_hidden"] = "Face-down card {0} of {1}, {2}, cost {3}",
            ["card_buy"] = "{0}, cost {1}, {2} of {3}",
            ["card_pick"] = "{0}, {1} of {2}",
            ["card_confirm_peek"] = "Press Enter again to stop looking at these cards and go on.",
            ["cards_in_category"] = "{0}: {1} cards",
            ["cards_in_category_one"] = "{0}: 1 card",
            ["tab"] = "{0} tab, {1} points each",
            ["opt_music"] = "Music volume",
            ["opt_sfx"] = "Sound effects volume",
            ["opt_dice"] = "Dice animations",
            ["opt_tutorial"] = "Replay tutorial",
            ["opt_new_equipment"] = "New equipment cards",
            ["tab_one"] = "{0} tab, 1 point each",
            ["tab_own"] = "{0} tab",
            ["tab_current"] = "current",
            ["slot"] = "Slot {0}: {1}",
            ["save_done"] = "Game saved in slot {0}.",
            ["save_replaced"] = "Game saved in slot {0}, in place of the old save.",
            ["load_empty"] = "Slot {0} is empty: there is no game to load.",
            ["load_failed"] = "The game in slot {0} could not be loaded.",
            ["obj_Button_Select"] = "Show the cards you selected",
            ["cards_face_down"] = "Cards are face down on this difficulty",
            ["cards_selected_list"] = "Your selected cards",
            ["cards_count"] = "{0} cards",
            ["cards_count_one"] = "1 card",
            ["cards_none"] = "No cards to choose from",
            ["category_locked"] = "Only this kind of card can be taken here.",
            ["buy_special"] = "Special cards cannot be bought.",
            ["buy_full"] = "You cannot carry more than 13 cards.",
            ["buy_one_gun"] = "You can have only one gun.",
            ["buy_one_heavy"] = "You can have only one heavy weapon.",
            ["buy_no_points"] = "Not enough points.",
            ["eq_ask_reload"] = "Choose the weapon to reload with a spare clip.",
            ["eq_confirm_discard"] = "Press Enter again to discard {0}.",

            ["type_Zombie"] = "zombie",
            ["type_ChaosAgent"] = "chaos agent",
            ["type_Door"] = "door",
            ["type_MeatMachine"] = "meat machine",
            ["type_Mutant"] = "mutant",
            ["type_RatPack"] = "rat pack",
            ["hits_Zombie"] = "zombies",
            ["hits_ChaosAgent"] = "chaos agents",
            ["hits_Door"] = "doors",
            ["hits_MeatMachine"] = "meat machines",
            ["hits_Mutant"] = "mutants",
            ["hits_RatPack"] = "rat packs",
            ["type_ContaminatedRatPack"] = "contaminated rat pack",
            ["type_Darkness"] = "Darkness",
            ["type_Slime"] = "slime",

            // Equipment
            ["eq_uses"] = "{0} of {1} uses left",
            ["eq_clips"] = "{0} spare clips",
            ["eq_cats_on"] = "with CATS",
            ["eq_scrambled"] = "scrambled for another {0} of game time",
            ["eq_works_again"] = "works again",
            ["eq_cost"] = "Cost {0} points",
            ["eq_electrical"] = "electrical",
            ["eq_cats_attached"] = "CATS sight attached",
            ["eq_cats_possible"] = "can take a CATS sight",
            ["eq_discard"] = "discarded after use",
            ["eq_gained"] = "Gained {0}",
            ["eq_lost"] = "Lost {0}",
            ["eq_none"] = "No equipment.",
            ["hit_numbers"] = "Score needed with 2 dice: {0}",
            ["hit_entry"] = "{0} {1}",

            // Dice
            ["dice_one"] = "Dice: {0}.",
            ["dice_many"] = "Dice: {0}, total {1}.",
            ["dice_best_of"] = "Rolls: {0}, best {1}.",
            ["dice_plus"] = "Plus {0} makes {1}.",
            ["dice_enemy"] = "Enemy dice: {0}, total {1}.",

            // Stats
            ["stat_wounds"] = "Wounds {0} of {1}",
            ["stat_endurance"] = "Endurance {0}, venom {1}, radiation {2}",
            ["stat_hth"] = "Hand-to-hand {0}",
            ["stat_hth_mod"] = "({0} this fight)",
            ["stat_marksman"] = "Marksmanship {0}",
            ["stat_reflex"] = "Reflexes {0}",
            ["stat_skill"] = "Skill: {0}",
            ["stat_skill_none"] = "Skill not rolled yet",
            ["stat_points"] = "Equipment points {0}",
            ["stat_wounds_change"] = "Wounds {0} of {1} {2}",
            ["stat_endurance_change"] = "Endurance {0} {1}",
            ["stat_venom_change"] = "Venom {0} of {1} {2}",
            ["stat_radiation_change"] = "Radiation {0} of {1} {2}",
            ["stat_hth_change"] = "Hand-to-hand {0}",
            ["stat_hthmod_change"] = "Hand-to-hand modifier {0}",
            ["stat_marksman_change"] = "Marksmanship {0}",
            ["stat_reflex_change"] = "Reflexes {0}",
            ["stat_skill_change"] = "Skill: {0}",
            ["stat_points_change"] = "Equipment points {0}",
            ["stat_rolled"] = "{0}: {1}",
            ["time_left_day"] = "{0} left",
            ["time_left_night"] = "{0} left, night",
            ["night_falls"] = "Night has fallen, {0} left",
            ["deck_one"] = "deck one",
            ["deck_two"] = "deck two",
            ["deck_position"] = "{0}, card {1} of {2}",
            ["deck_exit_rounds"] = "Escaping the building: {0} cards to go",
            ["deck_bypass"] = "Secret passage: {0} cards can be bypassed",
            ["difficulty_GD_Easy"] = "Easy",
            ["difficulty_GD_Medium"] = "Medium",
            ["difficulty_GD_Classic"] = "Classic",
            ["status_difficulty"] = "Difficulty: {0}",
            ["skill_ST_Marksman"] = "Marksman",
            ["skill_ST_Endurance"] = "Endurance",
            ["skill_ST_Reflexes"] = "Agility",
            ["skill_ST_Melee"] = "Strength",
            ["skill_ST_Climbing"] = "Climbing",
            ["skill_ST_Hiding"] = "Hiding",

            // Achievements
            ["ach_unlocked"] = "unlocked",
            ["ach_locked"] = "locked",

            // Panels
            ["panel_title"] = "{0}, {1} items",
            ["panel_title_one"] = "{0}, 1 item",
            ["panel_closed"] = "Closed.",
            ["panel_equipment"] = "Your equipment",
            ["panel_log"] = "Game log",
            ["panel_settings"] = "Mod settings",
            ["log_empty"] = "Nothing has happened yet.",
            ["set_actions"] = "Announce choices",
            ["set_dice"] = "Announce dice",
            ["set_stats"] = "Announce stat changes",
            ["set_equipment"] = "Announce equipment changes",
            ["set_tutorials"] = "Read tutorial boxes",
            ["set_time"] = "Announce time left every so many minutes",
            ["set_log"] = "Write speech to the log file",

            // Help
            ["help_menu"] = "Up and Down arrows: move through the buttons, switches, sliders and texts of the screen.\nEnter or Space: press the button, or switch a checkbox on or off.\nLeft and Right arrows: change a slider.\nI: the details of the focused item, or the item again when it has none.\nEscape or Backspace: back.",
            ["help_cards"] = "Up and Down arrows, or Tab and Shift+Tab: move through the cards and buttons; Home and End: first and last item.\nEnter or Space on a card in the equipment shop: buy it or put it back; at a dump: take it or put it back; then press Continue.\nEnter on a card when choosing one (a weapon, an item, an enemy): choose it at once; Space: only select it.\nEnter on a card when discarding an item or looking at the Remote Camera's cards: select it; Enter again on the same card: confirm.\nI: everything printed on the card; on your own cards opened with Shift+E the cards are only read.\nLeft and Right arrows: previous or next kind of equipment, where the screen has tabs (the shop, and your own cards when the game lets you switch kinds).\nP: points and items left, in the shop and at a dump; elsewhere P jumps to a card like the other letters.\nEscape or Backspace: back without choosing, where the screen has a Cancel button.",
            ["help_board"] = "Up and Down arrows, or Tab and Shift+Tab: move through message, choices, card, status and buttons.\nHome and End: first and last item (the message and the pause menu).\nPage Up and Page Down: previous or next group.\nEnter or Space: use the choice.\n1 to 4: use choice 1 to 4 directly.\nF: turn over the card.\nA: say the choices again.\nR: repeat the last message.\nC: describe the card.\nS: full status.\nW: wounds, endurance, venom and radiation.\nH: hand-to-hand, marksmanship, reflexes and skill.\nT: time left.\nN: which card of the deck this is.\nD: last dice roll.\nP: equipment points.\nE: list your equipment (E again closes it); Shift+E: open the equipment cards screen.\nL: game log, newest last (L again closes it).\nI: details of the focused item.\nAnother letter: jump to the next item starting with it.\nEscape or Backspace: pause menu.",
            ["help_panel"] = "Up and Down arrows: move through the list.\nI: details.\nEscape or Backspace, or the key that opened the list again: close it; a list opened from another list goes back to that list.",
            ["help_global"] = "F1: say the keys of this screen.\nShift+F1: open or close the list of every key and sound cue.\nF2: open or close the mod settings.\nF5: say where you are.\nF12: find the screen reader again and say which voice speaks.\nControl: stop speech.\nControl+Shift+D: write what is on this screen to the mod's log file, for a bug report.\nUp and Down arrows, Tab and Shift+Tab: previous and next item, in every list; hold an arrow to keep moving.\nHome and End: first and last item, in every list.\nPage Up and Page Down: previous or next group of items; in a long list without groups, 10 items.\nA letter: jump to the next item starting with it, in every list; on the game board only the letters that are not board keys.\nEnter and 1 to 4 on the number pad: the same as Enter and 1 to 4.",
            ["help_settings"] = "F2 opens the settings.\nUp and Down arrows: move through the settings.\nHome and End: first and last setting.\nEnter or Space: switch a setting on or off, or go to its next value; on a volume, play its sound.\nLeft and Right arrows: change a number, a volume, the language or the speech output.\nI: what a sound cue means.\nEscape or Backspace, or F2 again: close the settings; changes are saved at once.",

            // Key list (Shift+F1)
            ["panel_all_keys"] = "All keys and sound cues",
            ["achievement_unlocked"] = "Achievement unlocked: {0}. {1}",
            ["achname_ACHIEVEMENT_WIN_EASY"] = "Easy",
            ["achdesc_ACHIEVEMENT_WIN_EASY"] = "Beat the game on Easy setting.",
            ["achname_ACHIEVEMENT_WIN_MEDIUM"] = "Medium",
            ["achdesc_ACHIEVEMENT_WIN_MEDIUM"] = "Beat the game on Medium setting.",
            ["achname_ACHIEVEMENT_WIN_HARD"] = "Hard",
            ["achdesc_ACHIEVEMENT_WIN_HARD"] = "Beat the game on Hard setting.",
            ["achname_ACHIEVEMENT_ALL_ENDINGS"] = "Death and Glory",
            ["achdesc_ACHIEVEMENT_ALL_ENDINGS"] = "Discover all 9 Outcomes.",
            ["achname_ACHIEVEMENT_BYPASS_TRAPS"] = "Trap Trickster",
            ["achdesc_ACHIEVEMENT_BYPASS_TRAPS"] = "Use items to bypass 50 traps.",
            ["achname_ACHIEVEMENT_CHAIN_OF_SKULLS"] = "Chain of Skulls",
            ["achdesc_ACHIEVEMENT_CHAIN_OF_SKULLS"] = "Kill one of every enemy type in a single game.",
            ["achname_ACHIEVEMENT_THRONE_OF_SKULLS"] = "Throne of skulls",
            ["achdesc_ACHIEVEMENT_THRONE_OF_SKULLS"] = "Kill one of every enemy type in a single game on Classic difficulty.",
            ["achname_ACHIEVEMENT_DAMAGE_RADIATION"] = "Glowin'",
            ["achdesc_ACHIEVEMENT_DAMAGE_RADIATION"] = "Take 250 points of radiation damage.",
            ["achname_ACHIEVEMENT_DAMAGE_VENOM"] = "Turnin'",
            ["achdesc_ACHIEVEMENT_DAMAGE_VENOM"] = "Take 100 points of venom damage.",
            ["achname_ACHIEVEMENT_DAMAGE_WOUND"] = "Bleedin'",
            ["achdesc_ACHIEVEMENT_DAMAGE_WOUND"] = "Take 200 points of physical damage.",
            ["achname_ACHIEVEMENT_FISTO"] = "Fisto",
            ["achdesc_ACHIEVEMENT_FISTO"] = "Punch Darkness... Right in the face.",
            ["achname_ACHIEVEMENT_JUST_IN_SLIME"] = "Just in Slime",
            ["achdesc_ACHIEVEMENT_JUST_IN_SLIME"] = "Find a way to use Time Grenades on the Slime in the second deck to send it back in time.",
            ["achname_ACHIEVEMENT_KILLS_AGENT"] = "Chaos Crusher",
            ["achdesc_ACHIEVEMENT_KILLS_AGENT"] = "Kill 100 Agents in combat.",
            ["achname_ACHIEVEMENT_KILLS_DARKNESS"] = "Darkness Destroyer",
            ["achdesc_ACHIEVEMENT_KILLS_DARKNESS"] = "Kill Darkness 25 times on any difficulty.",
            ["achname_ACHIEVEMENT_KILLS_MEATMACHINE"] = "Meat Murderer",
            ["achdesc_ACHIEVEMENT_KILLS_MEATMACHINE"] = "Kill the Meat Machine 25 times in combat.",
            ["achname_ACHIEVEMENT_KILLS_MUTANT"] = "Mutant Masher",
            ["achdesc_ACHIEVEMENT_KILLS_MUTANT"] = "Kill 50 Mutants in combat.",
            ["achname_ACHIEVEMENT_KILLS_RAT"] = "Rat Remover",
            ["achdesc_ACHIEVEMENT_KILLS_RAT"] = "Kill 50 Rats in combat.",
            ["achname_ACHIEVEMENT_KILLS_SLIME"] = "Slime Slapper",
            ["achdesc_ACHIEVEMENT_KILLS_SLIME"] = "Kill 10 Slimes in combat.",
            ["achname_ACHIEVEMENT_KILLS_TOTAL"] = "Monster Massacre",
            ["achdesc_ACHIEVEMENT_KILLS_TOTAL"] = "Kill 1000 monsters in combat.",
            ["achname_ACHIEVEMENT_KILLS_TOTAL_2000"] = "The New York Chainsaw Massacre",
            ["achdesc_ACHIEVEMENT_KILLS_TOTAL_2000"] = "Kill 2000 enemies in combat.",
            ["achname_ACHIEVEMENT_KILLS_ZOMBIE"] = "Zombie Zapper",
            ["achdesc_ACHIEVEMENT_KILLS_ZOMBIE"] = "Kill 200 Zombies in combat.",
            ["achname_ACHIEVEMENT_KNIFE_FIGHT"] = "Don't bring a Chainsaw to a Knife fight",
            ["achdesc_ACHIEVEMENT_KNIFE_FIGHT"] = "Have your Chainsaw destroyed while having the Knife still in your inventory.",
            ["achname_ACHIEVEMENT_SEEMS_IRONIC"] = "Seems Ironic",
            ["achdesc_ACHIEVEMENT_SEEMS_IRONIC"] = "Kill the Suicide Cultist with an explosive weapon.",
            ["achievement_progress"] = "Achievement progress: {0}, {1} of {2}.",
            ["steam_achievements"] = "Steam achievements: {0} of {1} unlocked",
            ["actionhelp_AT_Ranged"] = "Shoot with a gun or the Laser Lance: choose the weapon, roll 2 dice for your Reflexes to fire before the enemy reaches you (not at a door), then 2 dice to hit; the message says the score needed.",
            ["actionhelp_AT_Melee"] = "Fight hand-to-hand, with a hand-to-hand weapon if you carry one: each round both sides roll 2 dice and add their hand-to-hand. If you win the enemy is destroyed, if you lose you take wounds, and a draw may give you a Lucky Shot.",
            ["choice_AT_Melee"] = "Hand-to-hand",
            ["actionhelp_AT_MeleeTool"] = "Use an item against this enemy, such as the Poison Needle, Throw Nets, Time Grenades or Flash Bombs. Some destroy it at once; otherwise you choose again.",
            ["choice_AT_MeleeTool"] = "Use item on the enemy",
            ["actionhelp_AT_Lucky"] = "Try a Lucky Shot with one of your guns: roll 1 die. 1 you shoot yourself, 2 your weapon is smashed, 3 you take a wound, 4 you miss, 5 a normal shot, 6 the enemy dies.",
            ["actionhelp_AT_TrapTool"] = "Use an item against this trap, such as the Wire-Cutter, the Lock Pick Set or the Rope Launcher.",
            ["choice_AT_TrapTool"] = "Use item on the trap",
            ["actionhelp_AT_Item"] = "While the card is still face down: use an item on it, such as the Remote Camera to look at the cards ahead, or a detector that has picked up a warning from this card. It usually takes 30 seconds.",
            ["choice_AT_Item"] = "Use item before turning over",
            ["actionhelp_AT_CATS"] = "Not offered by the game: it asks you to attach the C.A.T.S sight by itself after you buy it.",
            ["actionhelp_AT_DumpItem"] = "Take one equipment card of this dump's kind, free (13 cards at most; a gun only if you have none). A dump gives only one thing.",
            ["actionhelp_AT_DumpClip"] = "Take a spare clip for one of your weapons, free. A dump gives only one thing.",
            ["actionhelp_AT_DumpRefil"] = "Refill one of your used items, free. A dump gives only one thing.",
            ["actionhelp_AT_ExitClip"] = "Outside the building: buy a spare clip for one of your weapons for 2 equipment points; no time passes.",
            ["choice_AT_ExitClip"] = "Take clip for 2 points",
            ["actionhelp_AT_ExitRefill"] = "Outside the building: refill one of your used items for 2 equipment points; no time passes. While you have 2 points left and something to refill, the game does not offer going back in.",
            ["choice_AT_ExitRefill"] = "Take refill for 2 points",
            ["actionhelp_AT_SelectEnemy"] = "Choose which of the enemies here to fight next.",
            ["choice_AT_SelectEnemy"] = "Choose enemy",
            ["actionhelp_AT_Escape"] = "Try to run away: roll 1 die and get at least 2 against a zombie, 3 a rat pack, 4 a chaos agent, 5 a mutant or slime, 6 the Meat Machine. If you get away you lose up to 3 minutes; if not, the enemy hits you and the fight goes on.",
            ["actionhelp_AT_Hide"] = "Hiding skill: try to hide from the enemy before the fight starts; you need a 6 on 1 die, and if you fail you cannot try again.",
            ["actionhelp_AT_Climb"] = "Climbing skill: climb past the Chasm, or up the shaft of an Elevator instead of turning the card over.",
            ["actionhelp_AT_Continue"] = "Go on with this card: face the trap (some need a Reflexes roll), carry on from a room, or after a draw skip the Lucky Shot and fight the next round.",
            ["choice_AT_Continue"] = "Go on",
            ["choice_AT_Continue_trap"] = "Face the trap",
            ["choice_AT_Continue_lucky"] = "No Lucky Shot",
            ["actionhelp_AT_Retrace"] = "Go back around the locked door: it is passed, but 5 cards you have already met are shuffled back into the deck.",
            ["actionhelp_AT_StartReflex"] = "Roll 2 dice for your Reflexes: equal to or under the number in the message to shoot first, or to avoid the trap.",
            ["choice_AT_StartReflex"] = "Roll Reflexes",
            ["actionhelp_AT_StartMarksman"] = "Roll 2 dice to hit: at least the score in the message.",
            ["choice_AT_StartMarksman"] = "Roll to hit",
            ["actionhelp_AT_AutoMarksman"] = "Go on: no dice are rolled, the shot hits or misses for certain, as the message says.",
            ["choice_AT_AutoMarksman"] = "Shoot without rolling",
            ["actionhelp_AT_StartMelee"] = "Roll 2 dice for this round of hand-to-hand: more than the number in the message wins, the number itself is a draw.",
            ["choice_AT_StartMelee"] = "Roll hand-to-hand",
            ["actionhelp_AT_AutoMelee"] = "Go on: no dice are rolled, this round of hand-to-hand is won or lost for certain, as the message says.",
            ["choice_AT_AutoMelee"] = "Fight without rolling",
            ["actionhelp_AT_StartLucky"] = "Roll 1 die for the Lucky Shot.",
            ["choice_AT_StartLucky"] = "Roll Lucky Shot",
            ["actionhelp_AT_ClearItem"] = "Use an item before moving on, such as the Medi Kit: it takes 30 seconds, and a Wandering Zombie may come instead.",
            ["choice_AT_ClearItem"] = "Use item before moving on",
            ["actionhelp_AT_ReloadWeapon"] = "Load a spare clip into a weapon: it takes 30 seconds, and a Wandering Zombie appears on a 6 unless you carry the UV Emitter.",
            ["actionhelp_AT_Wait"] = "Wait 30 seconds; a Wandering Zombie appears on a 6 unless you carry the UV Emitter.",
            ["actionhelp_AT_EndTurn"] = "Move on to the next card.",
            ["choice_AT_EndTurn"] = "Next card",
            ["actionhelp_AT_Bypass"] = "Secret passage: pass this card without meeting it; it is turned over so you know what it was.",
            ["actionhelp_AT_StatRoll"] = "Roll the dice for this attribute, as the message explains.",
            ["choice_AT_StatRoll"] = "Roll for this attribute",
            ["actionhelp_AT_RollEnd"] = "At the start of a new game: begin creating your character. After a roll: go on to the next attribute; after the last one, to buying equipment.",
            ["choice_AT_RollEnd_start"] = "Begin character creation",
            ["actionhelp_AT_StatEnd"] = "Not offered by the game.",
            ["actionhelp_AT_StatEquipment"] = "Open the equipment shop to spend your equipment points (13 cards at most); you can change your choice until you begin the mission.",
            ["choice_AT_StatEquipment"] = "Buy equipment",
            ["actionhelp_AT_InitEnd"] = "Begin the mission with the equipment you chose; after escaping the building, go back in at the start of the current deck.",
            ["choice_AT_InitEnd"] = "Begin mission",
            ["choice_AT_InitEnd_return"] = "Go back in",
            ["actionhelp_AT_TutorialConfirm"] = "Close this tip and go on.",
            ["choice_AT_TutorialConfirm"] = "Close tip",
            ["actionhelp_AT_ExitBuilding"] = "Escape the building to get a working Laser Lance: it takes 2 to 12 more cards (none with the Teleporter); then you lose 1 to 6 minutes, recover wounds, get new equipment points to spend and start the current deck again.",
            ["actionhelp_AT_EnterBuilding"] = "Not offered by the game.",
            ["actionhelp_AT_GameEquipment"] = "After escaping the building: open the equipment shop to spend your new equipment points.",
            ["choice_AT_GameEquipment"] = "Buy equipment",
            ["keys_move"] = "Up and Down arrows, or Tab and Shift+Tab: move through the screen. Home and End: first and last item.",
            ["keys_press"] = "Enter or Space: press the focused button.",
            ["keys_switch"] = "Enter or Space on a checkbox: switch it on or off.",
            ["keys_adjust"] = "Left and Right arrows: change the focused slider.",
            ["keys_details"] = "I: details of the focused item.",
            ["keys_letters"] = "A letter: jump to the next item starting with it.",
            ["keys_back"] = "Escape or Backspace: back.",
            ["keys_back_cancel"] = "Escape or Backspace: back without choosing.",
            ["keys_back_no"] = "Escape or Backspace: answer No.",
            ["keys_back_skip"] = "Escape or Backspace: skip the comic.",
            ["keys_back_close"] = "Escape or Backspace: close the list.",
            ["keys_cards_move"] = "Up and Down arrows, or Tab and Shift+Tab: move through the cards and buttons. Home and End: first and last item.",
            ["keys_buy_card"] = "Enter or Space on a card: buy it, or put it back.",
            ["keys_take_card"] = "Enter or Space on a card: choose it, or put it back.",
            ["keys_choose_card"] = "Enter on a card: choose it at once.",
            ["keys_confirm_card"] = "Enter on a card: select it; Enter again on the same card: confirm.",
            ["keys_select_card"] = "Space on a card: only select it.",
            ["keys_card_details"] = "I: everything printed on the focused card.",
            ["keys_tabs"] = "Left and Right arrows: previous or next kind of equipment.",
            ["keys_tab_enter"] = "Enter or Space on a kind of equipment: show its cards.",
            ["keys_points"] = "P: points left and what to do.",
            ["keys_letters_other"] = "Other letters: jump to the next item starting with that letter.",
            ["keys_more"] = "Shift+F1: every key and sound cue.",
            ["keys_page_groups"] = "Page Up and Page Down: previous or next group.",
            ["keys_page_items"] = "Page Up and Page Down: {0} items back or forward.",
            ["keys_nothing"] = "No keys to use here yet.",
            ["help_panel_settings"] = "Up and Down arrows: move through the settings.\nHome and End: first and last setting.\nEnter or Space: switch the focused setting on or off, or go to its next value; on a volume, play its sound.\nLeft and Right arrows: change a number, a volume, the language or the speech output.\nI: what the focused sound cue means.\nEscape or Backspace, or F2 again: close the settings; changes are saved at once.",
            ["help_panel_keys"] = "Up and Down arrows: move through the keys and the sound cues.\nEnter on a sound cue: play it.\nEscape or Backspace, or Shift+F1 again: close the list.",
            ["help_panel_equipment"] = "Up and Down arrows: move through your equipment.\nI: everything printed on the focused card.\nEscape or Backspace, or E again: close the list.",
            ["help_panel_log"] = "Up and Down arrows: move through the messages; the newest is last.\nHome and End: first and last message.\nEscape or Backspace, or L again: close the list.",
            ["keys_section_global"] = "Keys everywhere:",
            ["keys_section_menu"] = "Keys in menus and on screens:",
            ["keys_section_board"] = "Keys on the game board:",
            ["keys_section_cards"] = "Keys on card screens:",
            ["keys_section_panel"] = "Keys in lists such as this one:",
            ["keys_section_settings"] = "Keys in the settings:",
            ["keys_section_cues"] = "Sound cues. Press Enter on one to hear it:",
            ["cue_line"] = "{0}: {1}",

            // Roles without the control type (setting SpeakRoles off)
            ["role_button_plain"] = "{0}",
            ["role_checkbox_plain"] = "{0}, {1}",
            ["role_radio_plain"] = "{0}, {1}",
            ["role_slider_plain"] = "{0}, {1} percent",
            ["role_number_plain"] = "{0}, {1}",

            // Settings
            ["set_group_speech"] = "Speech",
            ["set_group_sound"] = "Sound cues",
            ["set_group_other"] = "Other",
            ["set_language"] = "Language",
            ["set_language_auto"] = "automatic, {0}",
            ["set_speech"] = "Speech output",
            ["set_speech_auto"] = "automatic: NVDA when it runs, otherwise JAWS or the Windows voice",
            ["set_speech_helper"] = "JAWS or the Windows voice, even when NVDA runs",
            ["set_braille"] = "Show speech on a braille display (NVDA)",
            ["set_roles"] = "Say the kind of control (button, slider)",
            ["set_position"] = "Say the position in the list (1 of 10)",
            ["position"] = "{0} of {1}",
            ["set_room"] = "Announce the room of each new card",
            ["set_fullcard"] = "Read the whole card when it is turned over",
            ["set_turnhint"] = "Say how to turn over a new card",
            ["set_repeat"] = "Repeat the last message when back on the board",
            ["set_comic"] = "Describe each intro comic scene when it starts",
            ["set_achprogress"] = "Announce achievement progress",
            ["set_cues"] = "Sound cues",
            ["set_cue_volume"] = "Sound cue volume",
            ["set_cue_item"] = "{0} sound volume, {1}",
            ["set_reset"] = "Reset all settings to their defaults",
            ["set_reset_confirm"] = "Press Enter again within 3 seconds to reset every setting.",
            ["set_reset_done"] = "All settings are back to their defaults.",

            // Sound cues: name and meaning
            ["cue_Move"] = "Move",
            ["cuedesc_Move"] = "the focus moved to another item",
            ["cue_Edge"] = "Edge",
            ["cuedesc_Edge"] = "the start or the end of a list",
            ["cue_Activate"] = "Press",
            ["cuedesc_Activate"] = "a button was pressed",
            ["cue_Unavailable"] = "Unavailable",
            ["cuedesc_Unavailable"] = "the button is unavailable, or the game refused (not enough points, only one gun)",
            ["cue_ToggleOn"] = "Switched on",
            ["cuedesc_ToggleOn"] = "a setting was switched on",
            ["cue_ToggleOff"] = "Switched off",
            ["cuedesc_ToggleOff"] = "a setting was switched off",
            ["cue_Screen"] = "New screen",
            ["cuedesc_Screen"] = "another screen or dialog opened",
            ["cue_PanelOpen"] = "List opened",
            ["cuedesc_PanelOpen"] = "a list such as help, equipment or the log opened",
            ["cue_PanelClose"] = "List closed",
            ["cuedesc_PanelClose"] = "the list closed",
            ["cue_Choices"] = "Choices",
            ["cuedesc_Choices"] = "new choices are available on the game board",
            ["cue_Room"] = "New card",
            ["cuedesc_Room"] = "a new house card lies face down",
            ["cue_CardTurn"] = "Card turned",
            ["cuedesc_CardTurn"] = "the house card was turned over",
            ["cue_Enemy"] = "Enemy",
            ["cuedesc_Enemy"] = "the card is an enemy",
            ["cue_Trap"] = "Trap",
            ["cuedesc_Trap"] = "the card is a trap",
            ["cue_SafeRoom"] = "Safe room",
            ["cuedesc_SafeRoom"] = "the card is not an enemy or a trap (clear room, first aid, dump, secret passage)",
            ["cue_Dice"] = "Dice",
            ["cuedesc_Dice"] = "dice were rolled",
            ["cue_Damage"] = "Wounded",
            ["cuedesc_Damage"] = "you lost wounds",
            ["cue_Heal"] = "Healed",
            ["cuedesc_Heal"] = "you got wounds back",
            ["cue_Contamination"] = "Venom or radiation",
            ["cuedesc_Contamination"] = "your venom or radiation went up",
            ["cue_ItemGained"] = "Item gained",
            ["cuedesc_ItemGained"] = "you got a new item of equipment",
            ["cue_ItemLost"] = "Item lost",
            ["cuedesc_ItemLost"] = "you lost an item of equipment",
            ["cue_Select"] = "Card selected",
            ["cuedesc_Select"] = "a card was selected",
            ["cue_Deselect"] = "Card unselected",
            ["cuedesc_Deselect"] = "a card was unselected",
            ["cue_Time"] = "Clock",
            ["cuedesc_Time"] = "another stretch of game time has passed (see the time setting)",
            ["cue_Night"] = "Night",
            ["cuedesc_Night"] = "night has fallen: 30 minutes are left",
        };

        private static readonly HashSet<string> reportedMissing = new HashSet<string>();
        private static Dictionary<string, string> active = new Dictionary<string, string>();
        private static Dictionary<string, string> custom = new Dictionary<string, string>();
        private static string modDir;
        private static string setting = "auto";
        private static readonly Dictionary<string, DateTime> stamps = new Dictionary<string, DateTime>();
        private static float nextWatch;

        // The text of each file as it was last read: used again while another program holds the file.
        private static readonly Dictionary<string, string> lastRead = new Dictionary<string, string>();

        // The files whose newest text could not be read yet: they are looked at again at every check.
        private static readonly HashSet<string> held = new HashSet<string>();

        // The files that were gone at the last check: an editor may be about to put the new one in place.
        private static readonly HashSet<string> away = new HashSet<string>();

        // The language "auto" last chose: when its file cannot be read or is gone, English is used until it is back.
        private static string autoCode;

        // The files the texts in use come from, to name them when one of their lines is skipped.
        private static string activePath;
        private static string customPath;

        // Keys whose text could not be filled in, already logged: the screens are read several times a second.
        private static readonly HashSet<string> reportedBroken = new HashSet<string>();

        /// <summary>
        /// The lines of the files in use that are said in English because they would come out wrong (a stray brace,
        /// other {0} {1} than the English), as written to the log: key, file and why. Emptied when a language is loaded.
        /// </summary>
        internal static readonly List<string> Skipped = new List<string>();

        /// <summary>
        /// Tests only: the system language to use instead of the computer's, as a name of Unity's SystemLanguage
        /// ("Swedish") or a Windows language code ("hi-IN"). Init forgets it.
        /// </summary>
        internal static Func<string> SystemLanguageOverride;

        /// <summary>Code of the language in use ("en", "th"...).</summary>
        public static string Code { get; private set; } = "en";

        /// <summary>Name of the language in use, as written in its file.</summary>
        public static string LanguageName { get; private set; } = "English";

        public sealed class Choice
        {
            public string Code;
            public string Name;
        }

        /// <summary>Loads the language chosen by the setting and the player's strings.txt.</summary>
        public static void Init(string dir, string languageSetting)
        {
            modDir = dir;
            // A fresh start, also between tests: the computer's own language again.
            SystemLanguageOverride = null;
            nextWatch = 0f;
            autoCode = null;
            lastRead.Clear();
            stamps.Clear();
            held.Clear();
            Use(languageSetting);
        }

        /// <summary>Switches language: "auto", "en" or a file code. Unknown codes fall back to English.</summary>
        public static void Use(string languageSetting)
        {
            setting = string.IsNullOrEmpty(languageSetting) ? "auto" : languageSetting;
            string code = Resolve(setting);
            if (IsAuto(setting) && code != "en") autoCode = code;
            Skipped.Clear();
            reportedBroken.Clear();
            activePath = null;
            customPath = modDir != null ? Path.Combine(modDir, "strings.txt") : null;
            custom = customPath != null ? ReadCustom(customPath) : new Dictionary<string, string>();
            active = new Dictionary<string, string>();
            Code = "en";
            LanguageName = "English";
            if (code != "en" && modDir != null)
            {
                string path = Path.Combine(Path.Combine(modDir, "Languages"), code + ".txt");
                try
                {
                    if (File.Exists(path))
                    {
                        LanguageFile f = Read(path);
                        foreach (KeyValuePair<string, string> kv in f.Entries)
                        {
                            if (kv.Value.Length == 0) continue;
                            // A translation must fill in exactly what the English does, or it is said in English.
                            string problem = Problem(kv.Key, kv.Value, true);
                            if (problem != null)
                            {
                                Skip(kv.Key, path, problem);
                                continue;
                            }
                            active[kv.Key] = kv.Value;
                        }
                        activePath = path;
                        Code = code;
                        LanguageName = f.Name;
                    }
                    else
                    {
                        Log.Warn("Language file not found: " + path);
                    }
                }
                catch (Exception e)
                {
                    Log.Error("Could not read " + path + ": " + e.Message);
                }
            }
            Log.Info("Language: " + LanguageName + " (" + Code + "), " + active.Count + " translated texts");
            Game.GameText.Use(modDir, Code);
            RememberStamps();
        }

        /// <summary>The files the current language comes from: saving any of them reloads it in the game.</summary>
        private static IEnumerable<string> WatchedFiles()
        {
            if (modDir == null) yield break;
            yield return Path.Combine(modDir, "strings.txt");
            if (Code != "en")
            {
                yield return Path.Combine(Path.Combine(modDir, "Languages"), Code + ".txt");
                yield return Path.Combine(Game.GameText.GameDir(modDir), Code + ".txt");
            }
            else if (!string.Equals(setting, "en", StringComparison.OrdinalIgnoreCase))
            {
                // A language chosen before its file existed, or whose file could not be read or went away (also when "auto"
                // chose it): it is picked up as soon as the file is there.
                string waiting = IsAuto(setting) ? autoCode : setting.Trim();
                if (IsFileCode(waiting)) yield return Path.Combine(Path.Combine(modDir, "Languages"), waiting + ".txt");
            }
        }

        private static bool IsAuto(string languageSetting)
        {
            return string.Equals(languageSetting, "auto", StringComparison.OrdinalIgnoreCase);
        }

        private static DateTime Stamp(string path)
        {
            try
            {
                return File.Exists(path) ? File.GetLastWriteTimeUtc(path) : DateTime.MinValue;
            }
            catch (Exception)
            {
                return DateTime.MinValue;
            }
        }

        /// <summary>Why a file that is there cannot be read just now, opened as File.ReadAllText opens it; null when it can.</summary>
        private static string WhyUnreadable(string path)
        {
            if (!File.Exists(path)) return null;
            try
            {
                using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read)) return null;
            }
            catch (Exception e)
            {
                return e.Message;
            }
        }

        /// <summary>
        /// A language file as it is now, or as it was last read while another program holds it (that program is saving it,
        /// say): the player keeps the texts, and the next checks try again.
        /// </summary>
        internal static LanguageFile Read(string path)
        {
            string text;
            try
            {
                text = File.ReadAllText(path, Encoding.UTF8);
                lastRead[path] = text;
                held.Remove(path);
            }
            catch (Exception e)
            {
                Hold(path, e.Message);
                if (!lastRead.TryGetValue(path, out text)) throw;
            }
            return LanguageFile.FromText(text, path);
        }

        /// <summary>Notes a file that cannot be read now, and says so in the log once.</summary>
        private static void Hold(string path, string why)
        {
            if (held.Add(path)) Log.Warn("The language file cannot be read now, it is tried again until it can: " + path + ": " + why);
        }

        private static void RememberStamps()
        {
            var before = new Dictionary<string, DateTime>(stamps);
            stamps.Clear();
            away.Clear();
            foreach (string p in WatchedFiles())
            {
                DateTime stamp = Stamp(p);
                if (stamp == DateTime.MinValue) held.Remove(p);
                // The newest text of a held file is still to be read: its old time stays, so the next check sees a change.
                if (!held.Contains(p)) stamps[p] = stamp;
                else if (before.TryGetValue(p, out DateTime old)) stamps[p] = old;
            }
        }

        /// <summary>
        /// Called every frame: every 2 seconds checks whether a language file in use was saved, and reloads the
        /// language at once (no restart), so a translator hears a changed text right away.
        /// A file that another program holds, or that is gone for the moment (an editor puts a new one in its place), is
        /// left for the next check, so its texts are never lost to English. Returns true when something was reloaded.
        /// </summary>
        public static bool WatchFiles(float now)
        {
            if (now < nextWatch || modDir == null) return false;
            nextWatch = now + 2f;
            bool changed = false;
            foreach (string p in WatchedFiles())
            {
                bool known = stamps.TryGetValue(p, out DateTime before);
                DateTime stamp = Stamp(p);
                if (stamp != DateTime.MinValue) away.Remove(p);
                if (known && before == stamp) continue;
                // Gone since the last check: the whole check waits once. Still gone at the next one, it was deleted.
                if (stamp == DateTime.MinValue && away.Add(p)) return false;
                string why = WhyUnreadable(p);
                if (why == null) changed = true;
                else Hold(p, why);
            }
            if (!changed) return false;
            Use(setting);
            return true;
        }

        /// <summary>
        /// "auto" becomes the system language when the mod has a file for it, else English. A setting that cannot be
        /// the name of a file in CWAccess\Languages (IsFileCode) is English too, so a mistyped CWAccess.ini never stops
        /// the mod.
        /// </summary>
        public static string Resolve(string setting)
        {
            if (string.IsNullOrEmpty(setting)) setting = "auto";
            if (!string.Equals(setting, "auto", StringComparison.OrdinalIgnoreCase))
            {
                string code = setting.Trim();
                if (IsFileCode(code)) return code;
                // The setting comes last, without quotes around it: quotes typed into it ("th") are shown, and read by
                // a screen reader, once.
                Log.Warn("Language setting cannot be the name of a language file, English is used: " + Printable(setting));
                return "en";
            }
            // Without the mod's folder there are no files to choose from (and nothing to ask the computer).
            return modDir == null ? "en" : FileFor(SystemLanguageName());
        }

        // The characters Windows does not allow in a file name, besides the control characters.
        private const string NotInFileNames = "<>:\"/\\|?*";

        /// <summary>
        /// Whether a code from the Language setting can name a file in CWAccess\Languages: not empty, no folder in it
        /// ("..\th", "../th", "." or ".."), and none of the characters Windows refuses in a file name (a colon, a
        /// question mark, a tab...). Used before the code goes into a path.
        /// </summary>
        internal static bool IsFileCode(string code)
        {
            if (string.IsNullOrEmpty(code) || code == "." || code == "..") return false;
            foreach (char c in code)
            {
                if (c < ' ' || c == '\u007f' || NotInFileNames.IndexOf(c) >= 0) return false;
            }
            return true;
        }

        /// <summary>A setting as the log can show it: control characters as \uXXXX, so the line stays one line.</summary>
        private static string Printable(string s)
        {
            var b = new StringBuilder(s.Length);
            foreach (char c in s)
            {
                if (c < ' ' || c == '\u007f') b.Append("\\u").Append(((int)c).ToString("x4"));
                else b.Append(c);
            }
            return b.ToString();
        }

        /// <summary>
        /// Every language of Unity's SystemLanguage: its codes, most likely file name first, and other English names
        /// of it besides the enum name ("Name|codes|names"). Unity 4 spells Hungarian "Hugarian"; Unity 5 has both.
        /// </summary>
        private static readonly string[] SystemLanguages =
        {
            "Afrikaans|af", "Arabic|ar", "Basque|eu", "Belarusian|be", "Bulgarian|bg", "Catalan|ca",
            "Chinese|zh,zh-hans,zh-cn,zh-hant,zh-tw", "ChineseSimplified|zh-hans,zh-cn,zh-sg,zh|Chinese",
            "ChineseTraditional|zh-hant,zh-tw,zh-hk,zh-mo,zh|Chinese", "Czech|cs", "Danish|da", "Dutch|nl|Flemish",
            "English|en", "Estonian|et", "Faroese|fo", "Finnish|fi", "French|fr", "German|de", "Greek|el", "Hebrew|he,iw",
            "Hugarian|hu|Hungarian", "Hungarian|hu", "Icelandic|is", "Indonesian|id,in", "Italian|it", "Japanese|ja",
            "Korean|ko", "Latvian|lv", "Lithuanian|lt", "Norwegian|no,nb,nn", "Polish|pl", "Portuguese|pt", "Romanian|ro",
            "Russian|ru", "SerboCroatian|sh,hr,sr,bs|Serbo-Croatian,Croatian,Serbian,Bosnian", "Slovak|sk",
            "Slovenian|sl|Slovene", "Spanish|es", "Swedish|sv", "Thai|th", "Turkish|tr", "Ukrainian|uk", "Vietnamese|vi",
        };

        /// <summary>
        /// The language file for a system language (a SystemLanguage name, or a Windows code such as "pt-BR"), "en" when
        /// there is none: a file named with its code (sv.txt), else a regional one (pt-BR.txt for Portuguese), else
        /// one whose "# Language:" header names it (Svenska (Swedish)).
        /// </summary>
        private static string FileFor(string system)
        {
            var codes = new List<string>();
            var names = new List<string>();
            LanguageCodes(system, codes, names);
            if (codes.Count == 0 || codes[0] == "en") return "en";
            List<string> files = LanguageFiles();
            foreach (string c in codes)
            {
                foreach (string f in files) if (string.Equals(Path.GetFileNameWithoutExtension(f), c, StringComparison.OrdinalIgnoreCase)) return Path.GetFileNameWithoutExtension(f);
            }
            foreach (string c in codes)
            {
                foreach (string f in files)
                {
                    string code = Path.GetFileNameWithoutExtension(f);
                    if (code.StartsWith(c + "-", StringComparison.OrdinalIgnoreCase) || code.StartsWith(c + "_", StringComparison.OrdinalIgnoreCase)) return code;
                }
            }
            foreach (string f in files)
            {
                string header = HeaderName(f);
                foreach (string n in names)
                {
                    if (System.Text.RegularExpressions.Regex.IsMatch(header, @"(?<!\p{L})" + System.Text.RegularExpressions.Regex.Escape(n) + @"(?!\p{L})", System.Text.RegularExpressions.RegexOptions.IgnoreCase))
                    {
                        return Path.GetFileNameWithoutExtension(f);
                    }
                }
            }
            return "en";
        }

        /// <summary>The file codes and English names that may stand for a system language.</summary>
        private static void LanguageCodes(string system, List<string> codes, List<string> names)
        {
            if (string.IsNullOrEmpty(system)) return;
            foreach (string entry in SystemLanguages)
            {
                string[] parts = entry.Split('|');
                if (!string.Equals(parts[0], system, StringComparison.OrdinalIgnoreCase)) continue;
                codes.AddRange(parts[1].Split(','));
                names.Add(parts[0]);
                if (parts.Length > 2) names.AddRange(parts[2].Split(','));
                return;
            }
            // A Windows code ("hi-IN", "fil"): the code itself, then the language without its country.
            if (!System.Text.RegularExpressions.Regex.IsMatch(system, "^[A-Za-z]{2,3}([-_][A-Za-z0-9]+)*$")) return;
            string full = system.Replace('_', '-').ToLowerInvariant();
            codes.Add(full);
            int dash = full.IndexOf('-');
            if (dash > 0) codes.Add(full.Substring(0, dash));
            string english = EnglishName(full);
            if (english.Length > 0) names.Add(english);
        }

        /// <summary>"Hindi" for "hi-IN"; empty when the runtime does not know the code.</summary>
        private static string EnglishName(string code)
        {
            try
            {
                string name = new System.Globalization.CultureInfo(code).EnglishName;
                int bracket = name.IndexOf(" (", StringComparison.Ordinal);
                return bracket > 0 ? name.Substring(0, bracket) : name;
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }

        /// <summary>The translations in CWAccess\Languages (not the template, nor an English file), by name.</summary>
        private static List<string> LanguageFiles()
        {
            var files = new List<string>();
            try
            {
                string dir = Path.Combine(modDir, "Languages");
                if (!Directory.Exists(dir)) return files;
                foreach (string path in Directory.GetFiles(dir, "*.txt"))
                {
                    string code = Path.GetFileNameWithoutExtension(path);
                    if (!string.Equals(code, "template", StringComparison.OrdinalIgnoreCase) && !string.Equals(code, "en", StringComparison.OrdinalIgnoreCase)) files.Add(path);
                }
            }
            catch (Exception e)
            {
                Log.Error("Could not list languages: " + e.Message);
            }
            files.Sort(StringComparer.OrdinalIgnoreCase);
            return files;
        }

        /// <summary>The "# Language:" header of a file; empty when it has none or still has the template's.</summary>
        private static string HeaderName(string path)
        {
            try
            {
                using (var r = new StreamReader(path, Encoding.UTF8))
                {
                    string line;
                    while ((line = r.ReadLine()) != null)
                    {
                        line = line.Trim().TrimStart('﻿');
                        if (line.Length == 0) continue;
                        if (!line.StartsWith("#")) break;
                        string c = line.TrimStart('#').Trim();
                        if (!c.StartsWith("Language:", StringComparison.OrdinalIgnoreCase)) continue;
                        c = c.Substring("Language:".Length).Trim();
                        // A copy of the template that still says "for example Deutsch (German)" is not German.
                        return c.IndexOf("name of your language", StringComparison.OrdinalIgnoreCase) >= 0 ? string.Empty : c;
                    }
                }
            }
            catch (Exception)
            {
                // Unreadable: not chosen by its header.
            }
            return string.Empty;
        }

        /// <summary>Unity's name of the system language ("Thai"); for one Unity does not know, the Windows code ("hi-IN").</summary>
        private static string SystemLanguageName()
        {
            if (SystemLanguageOverride != null) return SystemLanguageOverride();
            try
            {
                string name = SystemLanguage().ToString();
                return name != "Unknown" ? name : WindowsLanguage() ?? name;
            }
            catch (Exception)
            {
                return "Unknown";
            }
        }

        /// <summary>Separate so that choosing the language automatically works outside Unity too (the tests).</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static UnityEngine.SystemLanguage SystemLanguage()
        {
            return UnityEngine.Application.systemLanguage;
        }

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        private static extern ushort GetUserDefaultUILanguage();

        /// <summary>The Windows display language as a code ("hi-IN"); null when it cannot be found.</summary>
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static string WindowsLanguage()
        {
            try
            {
                return new System.Globalization.CultureInfo(GetUserDefaultUILanguage()).Name;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// English and every language file in CWAccess\Languages. One that another program holds has the name it was last
        /// read with; one never read is left out, and does not hide the others.
        /// </summary>
        public static List<Choice> Available()
        {
            var list = new List<Choice> { new Choice { Code = "en", Name = "English" } };
            try
            {
                string dir = modDir != null ? Path.Combine(modDir, "Languages") : null;
                if (dir != null && Directory.Exists(dir))
                {
                    foreach (string path in Directory.GetFiles(dir, "*.txt"))
                    {
                        string code = Path.GetFileNameWithoutExtension(path);
                        if (code == "template" || code == "en") continue;
                        try
                        {
                            list.Add(new Choice { Code = code, Name = LanguageFile.Load(path).Name });
                        }
                        catch (Exception e)
                        {
                            if (lastRead.TryGetValue(path, out string text)) list.Add(new Choice { Code = code, Name = LanguageFile.FromText(text, path).Name });
                            else Log.Warn("Language file left out of the list, it cannot be read now: " + path + ": " + e.Message);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Log.Error("Could not list languages: " + e.Message);
            }
            return list;
        }

        private static Dictionary<string, string> ReadCustom(string path)
        {
            var d = new Dictionary<string, string>();
            if (!File.Exists(path)) return d;
            try
            {
                foreach (KeyValuePair<string, string> kv in Read(path).Entries)
                {
                    // The player's own lines may leave a filled-in part out, but not add one or have a stray brace.
                    string problem = Problem(kv.Key, kv.Value, false);
                    if (problem != null)
                    {
                        Skip(kv.Key, path, problem);
                        continue;
                    }
                    d[kv.Key] = kv.Value;
                }
                Log.Info("Loaded " + d.Count + " texts from " + path);
            }
            catch (Exception e)
            {
                Log.Error("Could not read " + path + ": " + e.Message);
            }
            return d;
        }

        public static string TryGet(string key)
        {
            if (custom.TryGetValue(key, out string s)) return s;
            if (active.TryGetValue(key, out s)) return s;
            return texts.TryGetValue(key, out s) ? s : null;
        }

        public static string Get(string key, params object[] args)
        {
            string s = TryGet(key);
            if (s == null)
            {
                if (reportedMissing.Add(key)) Log.Warn("Missing text: " + key);
                return args.Length == 0 ? key : key + " " + string.Join(" ", Array.ConvertAll(args, a => Convert.ToString(a)));
            }
            if (args.Length == 0) return s;
            try
            {
                return string.Format(s, args);
            }
            catch (Exception)
            {
                // Only a text that slipped past the checks when it was loaded: the English one, filled in, instead.
                // Unity's old Mono throws more than FormatException for some braces, such as one at the very end.
                if (reportedBroken.Add(key)) Skip(key, SourceOf(key), "it cannot be filled in");
                if (texts.TryGetValue(key, out string english) && english != s)
                {
                    try
                    {
                        return string.Format(english, args);
                    }
                    catch (Exception)
                    {
                        // Fall through.
                    }
                }
                return key + " " + string.Join(" ", Array.ConvertAll(args, a => Convert.ToString(a)));
            }
        }

        /// <summary>A control's spoken text: "{name}, button" or just the name when control types are not spoken.</summary>
        public static string Role(string roleKey, params object[] args)
        {
            if (!Settings.SpeakRoles.Value && TryGet(roleKey + "_plain") != null) return Get(roleKey + "_plain", args);
            return Get(roleKey, args);
        }

        /// <summary>
        /// Why a line of a language file or strings.txt would come out wrong, or null: a brace that is not part of {0},
        /// {1}... ("{{" and "}}" stand for a brace), or other placeholders than the English text. A translation must
        /// fill in the same ones (same); the player's strings.txt may leave some out.
        /// </summary>
        private static string Problem(string key, string text, bool same)
        {
            List<int> used = Placeholders(text);
            if (used == null) return "a stray { or }";
            if (!texts.TryGetValue(key, out string english)) return null;
            List<int> wanted = Placeholders(english) ?? new List<int>();
            bool fits = same ? used.Count == wanted.Count && used.TrueForAll(wanted.Contains) : used.TrueForAll(wanted.Contains);
            return fits ? null : "other {0} {1} than the English";
        }

        /// <summary>
        /// The {0}, {1}... a text fills in, smallest first; null when a brace belongs to none of them. Stricter than
        /// string.Format ({0:N} and {0,5} are refused too), so a text accepted here formats the same in every runtime.
        /// </summary>
        internal static List<int> Placeholders(string s)
        {
            var found = new List<int>();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '}')
                {
                    if (i + 1 < s.Length && s[i + 1] == '}')
                    {
                        i++;
                        continue;
                    }
                    return null;
                }
                if (c != '{') continue;
                if (i + 1 < s.Length && s[i + 1] == '{')
                {
                    i++;
                    continue;
                }
                int j = i + 1;
                int n = 0;
                while (j < s.Length && j - i <= 6 && s[j] >= '0' && s[j] <= '9') n = n * 10 + (s[j++] - '0');
                if (j == i + 1 || j >= s.Length || s[j] != '}') return null;
                if (!found.Contains(n)) found.Add(n);
                i = j;
            }
            found.Sort();
            return found;
        }

        /// <summary>A line said in English instead of the file's: logged with its key and file, and kept for the tests.</summary>
        private static void Skip(string key, string file, string why)
        {
            string line = key + " in " + file + ": " + why;
            Skipped.Add(line);
            Log.Warn("Said in English instead: " + line);
        }

        /// <summary>The file the text of a key in use comes from.</summary>
        private static string SourceOf(string key)
        {
            if (custom.ContainsKey(key)) return customPath;
            if (active.ContainsKey(key)) return activePath;
            return "the mod's English texts";
        }

        /// <summary>All built-in English texts, for the translation template and the tests.</summary>
        public static IEnumerable<KeyValuePair<string, string>> All => texts;

        /// <summary>The "##### " headings of the language files, in order.</summary>
        public static readonly string[] CategoryOrder =
        {
            "General speech", "Screens and menus", "Keys and help", "Game board", "Cards and equipment", "Achievements", "Mod settings", "Sound cues",
        };

        private static readonly string[][] CategoryPrefixes =
        {
            new[] { "keys_", "help_", "panel_" },
            new[] { "set_" },
            new[] { "achname_", "achdesc_", "achievement_", "steam_", "ach_" },
            new[] { "cue_", "cuedesc_" },
            new[] { "screen_", "obj_", "opt_", "difficulty_", "slot", "ach_", "steam_", "comic_", "load_", "save_" },
            new[] { "card_", "cards_", "category_", "type_", "tab", "buy_", "eq_" },
            new[] { "actionhelp_", "achievement_", "item_", "choice", "deck_", "room_", "time_", "log_", "dice_", "hit_", "hits_", "stat_", "skill_", "night", "venom", "turn" },
        };

        private static readonly string[] CategoryOfPrefixes = { "Keys and help", "Mod settings", "Achievements", "Sound cues", "Screens and menus", "Cards and equipment", "Game board" };

        /// <summary>The heading a text belongs under in the language files.</summary>
        public static string Category(string key)
        {
            for (int i = 0; i < CategoryPrefixes.Length; i++)
            {
                foreach (string p in CategoryPrefixes[i])
                {
                    if (key.StartsWith(p, StringComparison.Ordinal)) return CategoryOfPrefixes[i];
                }
            }
            return "General speech";
        }
    }
}
