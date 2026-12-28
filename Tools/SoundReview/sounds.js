// Candidate sounds per soundbank slot; every one is from freesound.org.
// ROUND lists the slots the page shows now; empty = all of them.
const ROUND=["Settle","Bag"];
const ALL_SLOTS=[
 {
  "slot": "Tick",
  "use": "A notch passing under the pawl: levers, rings, wheels. Heard constantly, so short and dry.",
  "isNew": false,
  "options": [
   {
    "id": 96151,
    "by": "BMacZero",
    "title": "SingleWind3.wav",
    "sec": 0.15,
    "lic": "CC0",
    "about": "One click of winding a small clock. Quiet, will be raised.",
    "mp3": "https://cdn.freesound.org/previews/96/96151_1554918-lq.mp3"
   },
   {
    "id": 752752,
    "by": "sprinkleCipher",
    "title": "Toy Electronic Typewriter Paper Knob Single Click",
    "sec": 0.23,
    "lic": "CC0",
    "about": "One step of a typewriter's paper knob.",
    "mp3": "https://cdn.freesound.org/previews/752/752752_14222278-lq.mp3"
   },
   {
    "id": 73265,
    "by": "willc2_45220",
    "title": "ratchet_clicks_short.aif",
    "sec": 0.34,
    "lic": "CC BY 3.0",
    "about": "Steel rod in a wrench ring: several clicks, one would be cut out.",
    "mp3": "https://cdn.freesound.org/previews/73/73265_1110400-lq.mp3"
   }
  ]
 },
 {
  "slot": "Clunk",
  "use": "A lever or knob dropping home into its notch.",
  "isNew": false,
  "options": [
   {
    "id": 623712,
    "by": "mediatheksuche",
    "title": "switching_a_rattling_lever_with_room_ambience.wav",
    "sec": 0.47,
    "lic": "CC0",
    "about": "A heavy mechanical lever being switched.",
    "mp3": "https://cdn.freesound.org/previews/623/623712_13793250-lq.mp3"
   },
   {
    "id": 96137,
    "by": "BMacZero",
    "title": "Thud2.wav",
    "sec": 0.58,
    "lic": "CC0",
    "about": "Low metal impact, like a hammer on a dense pipe.",
    "mp3": "https://cdn.freesound.org/previews/96/96137_1554918-lq.mp3"
   },
   {
    "id": 170633,
    "by": "Swedger",
    "title": "Clunky Metal Noise",
    "sec": 0.98,
    "lic": "CC0",
    "about": "Homemade metal clunk.",
    "mp3": "https://cdn.freesound.org/previews/170/170633_1352880-lq.mp3"
   }
  ]
 },
 {
  "slot": "Thud",
  "use": "A control running into its end stop. Also doors and drawers.",
  "isNew": false,
  "options": [
   {
    "id": 244983,
    "by": "ani_music",
    "title": "ANI Big Pipe Hit",
    "sec": 1.0,
    "lic": "CC0",
    "about": "Heavy, slightly detuned metallic ringing thud.",
    "mp3": "https://cdn.freesound.org/previews/244/244983_3008343-lq.mp3"
   },
   {
    "id": 640204,
    "by": "7of9Designs",
    "title": "Heavy Metal Thud on Ground",
    "sec": 0.75,
    "lic": "CC0",
    "about": "Heavy metal object hitting dirt, less ring.",
    "mp3": "https://cdn.freesound.org/previews/640/640204_12131847-lq.mp3"
   },
   {
    "id": 847732,
    "by": "j_soundeffects",
    "title": "Toolbox Big Drawer Close",
    "sec": 1.67,
    "lic": "CC BY 4.0",
    "about": "Big steel tool chest drawer closing; the slide before the hit can be cut.",
    "mp3": "https://cdn.freesound.org/previews/847/847732_14030247-lq.mp3"
   }
  ]
 },
 {
  "slot": "Clack",
  "use": "A toggle switch snapping over.",
  "isNew": false,
  "options": [
   {
    "id": 778444,
    "by": "BlondPanda",
    "title": "Metallic_Click",
    "sec": 0.61,
    "lic": "CC0",
    "about": "Small mechanical switch with a high metallic click.",
    "mp3": "https://cdn.freesound.org/previews/778/778444_8927049-lq.mp3"
   },
   {
    "id": 566176,
    "by": "njjjjjjjjjjjjjjjjjjjjjjjj",
    "title": "Flicking a Switch",
    "sec": 0.09,
    "lic": "CC0",
    "about": "Very short, dry switch flick.",
    "mp3": "https://cdn.freesound.org/previews/566/566176_10435241-lq.mp3"
   },
   {
    "id": 423957,
    "by": "pillwave",
    "title": "Toggle Switch",
    "sec": 0.35,
    "lic": "CC0",
    "about": "Toggle switch of a guitar pedal.",
    "mp3": "https://cdn.freesound.org/previews/423/423957_6164481-lq.mp3"
   }
  ]
 },
 {
  "slot": "Press",
  "use": "A push button bottoming out.",
  "isNew": false,
  "options": [
   {
    "id": 384698,
    "by": "bassmosphere",
    "title": "A relay switch being activated.",
    "sec": 0.19,
    "lic": "CC0",
    "about": "Relay from a 1970s pinball machine.",
    "mp3": "https://cdn.freesound.org/previews/384/384698_1067129-lq.mp3"
   },
   {
    "id": 839839,
    "by": "TommyListens",
    "title": "Heavy Button",
    "sec": 0.25,
    "lic": "CC0",
    "about": "Designed heavy button press.",
    "mp3": "https://cdn.freesound.org/previews/839/839839_17966231-lq.mp3"
   },
   {
    "id": 220194,
    "by": "GameAudio",
    "title": "Click Heavy",
    "sec": 0.5,
    "lic": "CC0",
    "about": "A heavier, darker click.",
    "mp3": "https://cdn.freesound.org/previews/220/220194_4100837-lq.mp3"
   }
  ]
 },
 {
  "slot": "Unpress",
  "use": "A push button springing back. Lighter than Press.",
  "isNew": false,
  "options": [
   {
    "id": 827346,
    "by": "Mihacappy",
    "title": "lever3.wav",
    "sec": 0.41,
    "lic": "CC0",
    "about": "Releasing the stop lever of a mower.",
    "mp3": "https://cdn.freesound.org/previews/827/827346_10594370-lq.mp3"
   },
   {
    "id": 94129,
    "by": "BMacZero",
    "title": "LightClunk1.wav",
    "sec": 0.37,
    "lic": "CC0",
    "about": "Light mechanical impact.",
    "mp3": "https://cdn.freesound.org/previews/94/94129_1554918-lq.mp3"
   },
   {
    "id": 367852,
    "by": "Jofae",
    "title": "Button Pressed",
    "sec": 0.31,
    "lic": "CC0",
    "about": "Press and release in one; the release half would be cut out.",
    "mp3": "https://cdn.freesound.org/previews/367/367852_6512973-lq.mp3"
   }
  ]
 },
 {
  "slot": "Print",
  "use": "The card printer after the big lever pull.",
  "isNew": false,
  "options": [
   {
    "id": 752067,
    "by": "qubodup",
    "title": "Mechanism Activation Sequence",
    "sec": 2.02,
    "lic": "CC0",
    "about": "A Berlin ticket stamping machine at work: several mechanical steps.",
    "mp3": "https://cdn.freesound.org/previews/752/752067_71257-lq.mp3"
   },
   {
    "id": 94120,
    "by": "BMacZero",
    "title": "Mechanical1.wav",
    "sec": 0.92,
    "lic": "CC0",
    "about": "One mechanical clank, like a cash register.",
    "mp3": "https://cdn.freesound.org/previews/94/94120_1554918-lq.mp3"
   },
   {
    "id": 530429,
    "by": "Garuda1982",
    "title": "ticket canceler machine stamp beat",
    "sec": 1.26,
    "lic": "CC0",
    "about": "A ticket machine's stamp. Quiet, will be raised.",
    "mp3": "https://cdn.freesound.org/previews/530/530429_2061858-lq.mp3"
   }
  ]
 },
 {
  "slot": "Fire",
  "use": "The main gun, heard from inside the ship.",
  "isNew": false,
  "options": [
   {
    "id": 239137,
    "by": "qubodup",
    "title": "Artillery Gunfire",
    "sec": 6.91,
    "lic": "CC0",
    "about": "Real artillery from US government footage. The uploader asks, but does not require, a link to the page.",
    "mp3": "https://cdn.freesound.org/previews/239/239137_71257-lq.mp3"
   },
   {
    "id": 91293,
    "by": "baefild",
    "title": "uncompressed cannon.aif",
    "sec": 5.11,
    "lic": "CC BY 4.0",
    "about": "A miniature cannon firing, with a long tail.",
    "mp3": "https://cdn.freesound.org/previews/91/91293_1446276-lq.mp3"
   },
   {
    "id": 448002,
    "by": "Kneeling",
    "title": "cannon.mp3",
    "sec": 5.36,
    "lic": "CC0",
    "about": "Game cannon with some chain noise.",
    "mp3": "https://cdn.freesound.org/previews/448/448002_7811934-lq.mp3"
   }
  ]
 },
 {
  "slot": "Rattle",
  "use": "A blocked lever knocking against its cover; every refused action.",
  "isNew": false,
  "options": [
   {
    "id": 321087,
    "by": "BenjaminNelan",
    "title": "Door Locked",
    "sec": 0.62,
    "lic": "CC0",
    "about": "Trying a locked door. Reads as 'no' at once.",
    "mp3": "https://cdn.freesound.org/previews/321/321087_1196020-lq.mp3"
   },
   {
    "id": 543693,
    "by": "Latawoo",
    "title": "WrenchFiddle.wav",
    "sec": 1.48,
    "lic": "CC0",
    "about": "A wrench fiddling with something.",
    "mp3": "https://cdn.freesound.org/previews/543/543693_11635935-lq.mp3"
   },
   {
    "id": 160085,
    "by": "jorickhoofd",
    "title": "Metal rattle",
    "sec": 1.34,
    "lic": "CC BY 4.0",
    "about": "Slow metal rattle. Quiet, will be raised.",
    "mp3": "https://cdn.freesound.org/previews/160/160085_2888453-lq.mp3"
   }
  ]
 },
 {
  "slot": "Splash",
  "use": "A shell landing far away, heard through the hull.",
  "isNew": false,
  "options": [
   {
    "id": 147876,
    "by": "ZeSoundResearchInc.",
    "title": "DepthBomb_01.aif",
    "sec": 7.97,
    "lic": "CC0",
    "about": "Deep underwater explosion with sub-bass. Would be shortened.",
    "mp3": "https://cdn.freesound.org/previews/147/147876_2101444-lq.mp3"
   },
   {
    "id": 519008,
    "by": "Sheyvan",
    "title": "Water Explosion",
    "sec": 2.0,
    "lic": "CC0",
    "about": "Heavy water burst.",
    "mp3": "https://cdn.freesound.org/previews/519/519008_3248005-lq.mp3"
   },
   {
    "id": 442773,
    "by": "qubodup",
    "title": "Big Water Splash",
    "sec": 2.17,
    "lic": "CC0",
    "about": "Bright, large splash: closer by.",
    "mp3": "https://cdn.freesound.org/previews/442/442773_71257-lq.mp3"
   }
  ]
 },
 {
  "slot": "Motor",
  "use": "The gun's turning motor. Must loop seamlessly.",
  "isNew": false,
  "options": [
   {
    "id": 700034,
    "by": "JotrainG",
    "title": "Electric Train Motor Idle - Loop",
    "sec": 2.43,
    "lic": "CC0",
    "about": "Idling electric train, already made as a loop.",
    "mp3": "https://cdn.freesound.org/previews/700/700034_14219512-lq.mp3"
   },
   {
    "id": 54522,
    "by": "cumesoftware",
    "title": "elevatormotor1.wav",
    "sec": 19.09,
    "lic": "CC BY 3.0",
    "about": "Elevator motor with variation. Reworked from a sound by pempi, who would be credited too.",
    "mp3": "https://cdn.freesound.org/previews/54/54522_666662-lq.mp3"
   }
  ]
 },
 {
  "slot": "Tube",
  "use": "A card canister sucked into the pneumatic tube.",
  "isNew": false,
  "options": [
   {
    "id": 855977,
    "by": "Hazelr1ver",
    "title": "Suction tube with fade in and pop",
    "sec": 2.46,
    "lic": "CC0",
    "about": "Made as a pneumatic tube effect.",
    "mp3": "https://cdn.freesound.org/previews/855/855977_16746080-lq.mp3"
   },
   {
    "id": 414694,
    "by": "Mafon2",
    "title": "Sucking in",
    "sec": 3.59,
    "lic": "CC0",
    "about": "Long breath of air being sucked in.",
    "mp3": "https://cdn.freesound.org/previews/414/414694_1196472-lq.mp3"
   },
   {
    "id": 131931,
    "by": "mcpable",
    "title": "Slips air release v4",
    "sec": 2.14,
    "lic": "CC0",
    "about": "Air pressure release on an oil rig.",
    "mp3": "https://cdn.freesound.org/previews/131/131931_1542102-lq.mp3"
   }
  ]
 },
 {
  "slot": "TubeArrive",
  "use": "A canister dropping out of the tube in the receiving room.",
  "isNew": false,
  "options": [
   {
    "id": 131304,
    "by": "reg7783",
    "title": "air_nailer_single_shot_1.wav",
    "sec": 1.03,
    "lic": "CC0",
    "about": "Pneumatic nailer: air and a hard hit, small room echo.",
    "mp3": "https://cdn.freesound.org/previews/131/131304_2394357-lq.mp3"
   },
   {
    "id": 650573,
    "by": "h2p34",
    "title": "Metal Canister Impact Hard",
    "sec": 1.31,
    "lic": "CC0",
    "about": "Layered metal impact.",
    "mp3": "https://cdn.freesound.org/previews/650/650573_9534185-lq.mp3"
   },
   {
    "id": 513304,
    "by": "charlesart",
    "title": "pop n hiss.wav",
    "sec": 1.23,
    "lic": "CC0",
    "about": "Synthetic pop with a hiss.",
    "mp3": "https://cdn.freesound.org/previews/513/513304_10403568-lq.mp3"
   }
  ]
 },
 {
  "slot": "Stamp",
  "use": "ACCEPT or REFUSE inked on an order.",
  "isNew": true,
  "options": [
   {
    "id": 470710,
    "by": "I.fekry",
    "title": "traditional stamp.wav",
    "sec": 1.59,
    "lic": "CC0",
    "about": "Traditional rubber stamp; the silence before it would be cut.",
    "mp3": "https://cdn.freesound.org/previews/470/470710_9906084-lq.mp3"
   },
   {
    "id": 362624,
    "by": "kermite607",
    "title": "Stamp",
    "sec": 0.58,
    "lic": "CC0",
    "about": "A stamp on a sheet of paper.",
    "mp3": "https://cdn.freesound.org/previews/362/362624_3165091-lq.mp3"
   }
  ]
 },
 {
  "slot": "Paper",
  "use": "Tearing a slip off the intercom, moving papers.",
  "isNew": true,
  "options": [
   {
    "id": 10428,
    "by": "batchku",
    "title": "rustle.paper_Tear_9.aif",
    "sec": 0.51,
    "lic": "CC0",
    "about": "One short tear.",
    "mp3": "https://cdn.freesound.org/previews/10/10428_186-lq.mp3"
   },
   {
    "id": 272028,
    "by": "aldenroth2",
    "title": "Ripping Paper",
    "sec": 1.96,
    "lic": "CC0",
    "about": "A longer rip by hand.",
    "mp3": "https://cdn.freesound.org/previews/272/272028_5165013-lq.mp3"
   },
   {
    "id": 444431,
    "by": "MTJohnson",
    "title": "Sliding Envelope.wav",
    "sec": 1.15,
    "lic": "CC0",
    "about": "An envelope sliding over a desk. Very quiet, so noise may show when raised.",
    "mp3": "https://cdn.freesound.org/previews/444/444431_8522109-lq.mp3"
   }
  ]
 },
 {
  "slot": "Teleprinter",
  "use": "The intercom printing a message.",
  "isNew": true,
  "options": [
   {
    "id": 675940,
    "by": "craigsmith",
    "title": "S24-01 Teletype or printing machine.wav",
    "sec": 15.9,
    "lic": "CC0",
    "about": "Teletype from an old effects library.",
    "mp3": "https://cdn.freesound.org/previews/675/675940_2524442-lq.mp3"
   },
   {
    "id": 19488,
    "by": "Halleck",
    "title": "Teletype.flac",
    "sec": 20.62,
    "lic": "CC BY 4.0",
    "about": "A real teletype being typed on, including paper torn off.",
    "mp3": "https://cdn.freesound.org/previews/19/19488_6281-lq.mp3"
   },
   {
    "id": 466474,
    "by": "joedeshon",
    "title": "daisy_wheel_word_processor.wav",
    "sec": 22.75,
    "lic": "CC0",
    "about": "1980s daisy-wheel printer: faster and more modern.",
    "mp3": "https://cdn.freesound.org/previews/466/466474_1218676-lq.mp3"
   }
  ]
 },
 {
  "slot": "Hoist",
  "use": "The magazine hoist lifting a shell. Must loop.",
  "isNew": true,
  "options": [
   {
    "id": 186731,
    "by": "zaphod1984",
    "title": "Freight Elevator",
    "sec": 35.0,
    "lic": "CC0",
    "about": "Old freight elevator with heavy metal doors.",
    "mp3": "https://cdn.freesound.org/previews/186/186731_3301879-lq.mp3"
   },
   {
    "id": 454148,
    "by": "kyles",
    "title": "ratchet pulley winch pull",
    "sec": 3.83,
    "lic": "CC0",
    "about": "Ratchet pulley winch, more rattle than motor.",
    "mp3": "https://cdn.freesound.org/previews/454/454148_612689-lq.mp3"
   },
   {
    "id": 17077,
    "by": "lgarrett",
    "title": "lg freight elevator.wav",
    "sec": 18.76,
    "lic": "CC BY 3.0",
    "about": "Very deep freight elevator hum; needs decent speakers.",
    "mp3": "https://cdn.freesound.org/previews/17/17077_58726-lq.mp3"
   }
  ]
 },
 {
  "slot": "Incoming",
  "use": "An enemy shell on its way to us.",
  "isNew": true,
  "options": [
   {
    "id": 241838,
    "by": "Zagge28",
    "title": "Incoming mortar 3",
    "sec": 2.15,
    "lic": "CC0",
    "about": "Incoming mortar round.",
    "mp3": "https://cdn.freesound.org/previews/241/241838_4404989-lq.mp3"
   },
   {
    "id": 241840,
    "by": "Zagge28",
    "title": "Incoming mortar 1",
    "sec": 1.68,
    "lic": "CC0",
    "about": "Shorter, lower variant.",
    "mp3": "https://cdn.freesound.org/previews/241/241840_4404989-lq.mp3"
   }
  ]
 },
 {
  "slot": "HullHit",
  "use": "Our own hull taking a hit.",
  "isNew": true,
  "options": [
   {
    "id": 209772,
    "by": "Johnnyfarmer",
    "title": "Metal Boom",
    "sec": 2.06,
    "lic": "CC0",
    "about": "Metal impact with an explosion.",
    "mp3": "https://cdn.freesound.org/previews/209/209772_2012390-lq.mp3"
   },
   {
    "id": 376816,
    "by": "original_sound",
    "title": "Impact",
    "sec": 5.5,
    "lic": "CC BY 3.0",
    "about": "Solid metallic impact of heavy machinery, long tail.",
    "mp3": "https://cdn.freesound.org/previews/376/376816_6687700-lq.mp3"
   }
  ]
 },
 {
  "slot": "Alarm",
  "use": "The enemy has us plotted. Obnoxious, and at home in an old ship.",
  "isNew": true,
  "options": [
   {
    "id": 480898,
    "by": "Guialgarve",
    "title": "Submarine submersion alarm_mono_wave.wav",
    "sec": 17.06,
    "lic": "CC0",
    "about": "The diving alarm recorded inside an old Brazilian submarine. Three long blasts; one or two would be cut out.",
    "mp3": "https://cdn.freesound.org/previews/480/480898_10296283-lq.mp3"
   },
   {
    "id": 438717,
    "by": "craigsmith",
    "title": "G45-15-Hornlike Sub Alarm.wav",
    "sec": 11.81,
    "lic": "CC0",
    "about": "Old film effect: a quick series of blasts like a 1930s car horn, with some room noise.",
    "mp3": "https://cdn.freesound.org/previews/438/438717_2524442-lq.mp3"
   },
   {
    "id": 104882,
    "by": "CGEffex",
    "title": "Submarie dive horn_better.wav",
    "sec": 1.88,
    "lic": "CC BY 4.0",
    "about": "The classic dive horn, short and very loud. Would be repeated.",
    "mp3": "https://cdn.freesound.org/previews/104/104882_1386366-lq.mp3"
   },
   {
    "id": 882932,
    "by": "Qvantor",
    "title": "Factory Warning Buzzer",
    "sec": 6.15,
    "lic": "CC0",
    "about": "Three harsh buzzer blasts in a big hall (made with a synthesiser).",
    "mp3": "https://cdn.freesound.org/previews/882/882932_19512113-lq.mp3"
   },
   {
    "id": 678345,
    "by": "msx2plus",
    "title": "fire alarm bell",
    "sec": 7.85,
    "lic": "CC0",
    "about": "A shrill electric fire bell, ringing without a pause.",
    "mp3": "https://cdn.freesound.org/previews/678/678345_14784311-lq.mp3"
   },
   {
    "id": 418705,
    "by": "Mrtenant",
    "title": "alarm bell.mp3",
    "sec": 4.66,
    "lic": "CC0",
    "about": "Alarm bell of a tall ship, hand rung.",
    "mp3": "https://cdn.freesound.org/previews/418/418705_6684056-lq.mp3"
   }
  ]
 },
 {
  "slot": "Settle",
  "use": "The view arriving at another room, or at the computer or chart. Heard often, so played softly.",
  "isNew": true,
  "options": [
   {
    "id": 49008,
    "by": "chipfork71",
    "title": "Filing cabinet.wav",
    "sec": 1.98,
    "lic": "CC BY 4.0",
    "about": "A filing cabinet drawer rolling shut. Would be cut to the last bit of roll and the close.",
    "mp3": "https://cdn.freesound.org/previews/49/49008_513485-lq.mp3"
   },
   {
    "id": 452620,
    "by": "kyles",
    "title": "file cabinet metal locker hit or close drawer metal impact.wav",
    "sec": 1.31,
    "lic": "CC0",
    "about": "A steel cabinet drawer closing: short and dry.",
    "mp3": "https://cdn.freesound.org/previews/452/452620_612689-lq.mp3"
   },
   {
    "id": 481789,
    "by": "Crinkem",
    "title": "Metallic latch release.wav",
    "sec": 0.48,
    "lic": "CC0",
    "about": "A door latch, the lightest of the four.",
    "mp3": "https://cdn.freesound.org/previews/481/481789_3544425-lq.mp3"
   },
   {
    "id": 446110,
    "by": "JustInvoke",
    "title": "Hatch/Door Close",
    "sec": 1.78,
    "lic": "CC BY 4.0",
    "about": "A large metal hatch closing, the heaviest of the four.",
    "mp3": "https://cdn.freesound.org/previews/446/446110_758593-lq.mp3"
   }
  ]
 },
 {
  "slot": "Bag",
  "use": "A powder bag dropping into the cage.",
  "isNew": true,
  "options": [
   {
    "id": 623691,
    "by": "launchsite",
    "title": "sandbag pick up and drop.wav",
    "sec": 2.7,
    "lic": "CC0",
    "about": "A sandbag picked up and dropped. Only the drop near the end would be used.",
    "mp3": "https://cdn.freesound.org/previews/623/623691_7281605-lq.mp3"
   },
   {
    "id": 256561,
    "by": "sjnewton",
    "title": "Bag Drop.mp3",
    "sec": 1.51,
    "lic": "CC BY 3.0",
    "about": "A bag dropping, with some rustle after it.",
    "mp3": "https://cdn.freesound.org/previews/256/256561_2579844-lq.mp3"
   },
   {
    "id": 43607,
    "by": "FreqMan",
    "title": "sandbag.wav",
    "sec": 1.75,
    "lic": "CC BY 4.0",
    "about": "A theatre sandbag on a concrete floor.",
    "mp3": "https://cdn.freesound.org/previews/43/43607_92661-lq.mp3"
   },
   {
    "id": 434781,
    "by": "stephenbist",
    "title": "Luggage Drop 1.wav",
    "sec": 0.73,
    "lic": "CC0",
    "about": "A full travel bag dropping.",
    "mp3": "https://cdn.freesound.org/previews/434/434781_3781190-lq.mp3"
   }
  ]
 }
];
const SLOTS=ROUND.length?ALL_SLOTS.filter(s=>ROUND.includes(s.slot)):ALL_SLOTS;
