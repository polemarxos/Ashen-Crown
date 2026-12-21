"""Mixamo clip choices: short clip names -> pack file, and per-style maps from the game's clip keys.
Writes the selected FBX into the project and generates Scripts/Actors/MixamoStyles.cs.
Usage: python -I mx_map.py <packs_dir> <project_root> <anims.json>"""
import sys, os, shutil, json

packs, proj, anims_json = sys.argv[1], sys.argv[2], sys.argv[3]
meas = json.load(open(anims_json))
P = {'SS': 'Pro Sword and Shield Pack', 'GS': 'Great Sword Pack', 'AX': 'Pro Melee Axe Pack', 'MG': 'Pro Magic Pack',
     'BW': 'Pro Longbow Pack', 'ZS': 'Scary Zombie Pack', 'ZN': 'Not So Scary Zombie Pack', 'CR': 'Creature Pack',
     'IN': 'Male Injured Pack', 'EX': 'Extra', 'GS': 'Great Sword Pack'}

# short name -> (pack, file stem, loop)
C = {
    # shared human reactions / moves
    'MX_ReactFront': ('MG', 'Standing React Small From Front', 0),
    'MX_ReactLeft': ('MG', 'Standing React Small From Left', 0),
    'MX_ReactHead': ('BW', 'standing react small from headshot', 0),
    'MX_ReactLarge': ('MG', 'Standing React Large From Front', 0),
    'MX_DeathBack': ('MG', 'Standing React Death Backward', 0),
    'MX_DiveRoll': ('BW', 'standing dive forward', 0),
    'MX_DodgeBack': ('BW', 'standing dodge backward', 0),
    'MX_HitBack': ('MG', 'Standing React Small From Back', 0),
    'MX_HitRight': ('MG', 'Standing React Small From Right', 0),
    'MX_BigBack': ('MG', 'Standing React Large From Back', 0),
    'MX_BigLeft': ('MG', 'Standing React Large From Left', 0),
    'MX_BigRight': ('MG', 'Standing React Large From Right', 0),
    'MX_DeathFwd': ('MG', 'Standing React Death Forward', 0),
    'MX_DeathFwd2': ('BW', 'standing death forward 01', 0),
    'MX_DeathLeft': ('MG', 'Standing React Death Left', 0),
    'MX_DeathRight': ('MG', 'Standing React Death Right', 0),
    'MX_SS_Death2': ('SS', 'sword and shield death (2)', 0),
    'MX_ZB_Dying': ('ZS', 'zombie dying', 0),
    # stepping in place while the game turns the body (rotation left out of the pose: see UNBAKED)
    'MX_TurnL': ('MG', 'Standing Turn Left 90', 1),
    'MX_TurnR': ('MG', 'Standing Turn Right 90', 1),
    'MX_SS_TurnL': ('SS', 'sword and shield turn (2)', 1),
    'MX_SS_TurnR': ('SS', 'sword and shield turn', 1),
    'MX_AX_TurnL': ('AX', 'standing turn left 90', 1),
    'MX_AX_TurnR': ('AX', 'standing turn right 90', 1),
    'MX_ZB_TurnR': ('ZN', 'zombie turn', 1),
    'MX_CR_TurnL': ('CR', 'left turn 45', 1),
    'MX_CR_TurnR': ('CR', 'mutant right turn 90', 1),
    'MX_SS_Pivot': ('SS', 'sword and shield 180 turn', 0),
    'MX_RunStop': ('BW', 'standing run forward stop', 0),
    'MX_DodgeL': ('BW', 'standing dodge left', 0),
    'MX_DodgeR': ('BW', 'standing dodge right', 0),
    # more enemy blows and spells
    'MX_ZB_Kick': ('ZN', 'zombie kicking', 0),
    'MX_ZB_Bite': ('ZS', 'zombie neck bite', 0),
    'MX_MG_Atk1H2': ('MG', 'Standing 1H Magic Attack 02', 0),
    'MX_MG_Atk1H3': ('MG', 'Standing 1H Magic Attack 03', 0),
    'MX_CR_Leap': ('CR', 'jump attack', 0),
    # single downloads (Extra): dagger work, running diagonals, a start from a stand and a 180 out of a run
    'MX_DG_Idle': ('EX', 'knife idle', 1),
    'MX_DG_Stab1': ('EX', 'stabbing', 0),
    'MX_DG_Stab2': ('EX', 'stabbing (1)', 0),
    'MX_DG_Stab3': ('EX', 'stabbing (2)', 0),
    'MX_DG_Double': ('EX', 'double dagger stab', 0),
    'MX_JogFL': ('EX', 'jog forward diagonal (2)', 1),
    'MX_JogFR': ('EX', 'jog forward diagonal', 1),
    'MX_JogBL': ('EX', 'jog backward diagonal (2)', 1),
    'MX_JogBR': ('EX', 'jog backward diagonal', 1),
    'MX_JogL': ('EX', 'jog strafe left', 1),
    'MX_JogR': ('EX', 'jog strafe right', 1),
    'MX_RunStart': ('EX', 'idle to sprint', 0),
    'MX_RunPivot': ('EX', 'running turn 180', 0),
    # standing-still fidgets (looking about, checking the weapon), boss roars, slams and spells, landing from a drop
    'MX_SS_Fidget1': ('SS', 'sword and shield idle (2)', 0),
    'MX_SS_Fidget2': ('SS', 'sword and shield idle (3)', 0),
    'MX_AX_Fidget1': ('AX', 'standing idle looking ver. 1', 0),
    'MX_AX_Fidget2': ('AX', 'standing idle looking ver. 2', 0),
    'MX_UN_Fidget1': ('AX', 'unarmed idle looking ver. 1', 1),
    'MX_UN_Fidget2': ('AX', 'unarmed idle looking ver. 2', 1),
    'MX_BW_Fidget1': ('BW', 'standing idle 02 looking', 0),
    'MX_BW_Fidget2': ('BW', 'standing idle 03 examine', 0),
    'MX_AX_Thump': ('AX', 'standing taunt chest thump', 0),
    'MX_MG_Channel': ('MG', 'Standing 2H Cast Spell 01', 0),
    'MX_GS_JumpAtk': ('GS', 'great sword jump attack', 0),
    'MX_GS_Spin': ('GS', 'great sword high spin attack', 0),
    'MX_GS_Cast': ('GS', 'great sword casting', 0),
    'MX_LandRun': ('BW', 'fall a land to run forward', 0),
    'MX_LandIdle': ('BW', 'fall a land to standing idle 01', 0),
    'MX_StepDown': ('EX', 'descending stairs', 0),
    'MX_StepDownRun': ('EX', 'descending stairs run', 0),
    'MX_StepUp': ('EX', 'running up stairs', 0),
    'MX_WalkStop': ('EX', 'stop walking', 0),
    'MX_Roll': ('EX', 'sprinting forward roll', 0),
    'MX_Throw': ('EX', 'throw', 0),
    'MX_CastThrow': ('EX', 'casting spell', 0),
    'MX_Heal': ('EX', 'magic heal', 0),
    'MX_Summon': ('EX', 'spell casting', 0),
    'MX_WideCast': ('EX', 'wide arm spell casting', 0),
    'MX_MG_Area2': ('EX', 'standing 2h magic area attack 02', 0),
    'MX_MG_Clap': ('EX', 'standing 2h magic attack 05', 0),
    'MX_CrouchIdle': ('MG', 'Crouch Idle', 1),
    'MX_CrouchWalk': ('MG', 'Crouch Walk Forward', 1),
    # sword and shield
    'MX_SS_Idle': ('SS', 'sword and shield idle', 1),
    'MX_SS_IdleCalm': ('SS', 'sword and shield idle (4)', 1),
    'MX_SS_BlockIdle': ('SS', 'sword and shield block idle', 1),
    'MX_SS_Walk': ('SS', 'sword and shield walk', 1),
    'MX_SS_WalkBack': ('SS', 'sword and shield walk (2)', 1),
    'MX_SS_StrafeL': ('SS', 'sword and shield strafe (2)', 1),
    'MX_SS_StrafeR': ('SS', 'sword and shield strafe', 1),
    'MX_SS_RunL': ('SS', 'sword and shield strafe (3)', 1),
    'MX_SS_RunR': ('SS', 'sword and shield strafe (4)', 1),
    'MX_SS_Run': ('SS', 'sword and shield run', 1),
    'MX_SS_RunBack': ('SS', 'sword and shield run (2)', 1),
    'MX_SS_Slash': ('SS', 'sword and shield slash', 0),
    'MX_SS_Slash3': ('SS', 'sword and shield slash (3)', 0),
    'MX_SS_Slash5': ('SS', 'sword and shield slash (5)', 0),
    'MX_SS_Attack4': ('SS', 'sword and shield attack (4)', 0),
    'MX_SS_Leap': ('SS', 'sword and shield slash (2)', 0),
    'MX_SS_Block': ('SS', 'sword and shield block', 0),
    'MX_SS_Kick': ('SS', 'sword and shield kick', 0),
    'MX_SS_PowerUp': ('SS', 'sword and shield power up', 0),
    'MX_SS_Impact': ('SS', 'sword and shield impact', 0),
    'MX_SS_Impact2': ('SS', 'sword and shield impact (2)', 0),
    'MX_SS_Impact3': ('SS', 'sword and shield impact (3)', 0),
    'MX_SS_Death': ('SS', 'sword and shield death', 0),
    'MX_SS_CrouchIdle': ('SS', 'sword and shield crouch idle', 1),
    # magic
    'MX_MG_Idle': ('MG', 'standing idle', 1),
    'MX_MG_Idle2': ('MG', 'standing idle 02', 1),
    'MX_MG_Walk': ('MG', 'Standing Walk Forward', 1),
    'MX_MG_WalkBack': ('MG', 'Standing Walk Back', 1),
    'MX_MG_WalkL': ('MG', 'Standing Walk Left', 1),
    'MX_MG_WalkR': ('MG', 'Standing Walk Right', 1),
    'MX_MG_Run': ('MG', 'Standing Run Forward', 1),
    'MX_MG_RunBack': ('MG', 'Standing Run Back', 1),
    'MX_MG_RunL': ('MG', 'Standing Run Left', 1),
    'MX_MG_RunR': ('MG', 'Standing Run Right', 1),
    'MX_MG_Sprint': ('MG', 'Standing Sprint Forward', 1),
    'MX_MG_Cast1H': ('MG', 'Standing 1H Magic Attack 01', 0),
    'MX_MG_Cast1H2': ('MG', 'standing 1H cast spell 01', 0),
    'MX_MG_Cast2H': ('MG', 'Standing 2H Magic Attack 01', 0),
    'MX_MG_Area': ('MG', 'Standing 2H Magic Area Attack 01', 0),
    # axe
    'MX_AX_Idle': ('AX', 'standing idle', 1),
    'MX_AX_Walk': ('AX', 'standing walk forward', 1),
    'MX_AX_WalkBack': ('AX', 'standing walk back', 1),
    'MX_AX_WalkL': ('AX', 'standing walk left', 1),
    'MX_AX_WalkR': ('AX', 'standing walk right', 1),
    'MX_AX_Run': ('AX', 'standing run forward', 1),
    'MX_AX_RunBack': ('AX', 'standing run back', 1),
    'MX_AX_Horizontal': ('AX', 'standing melee attack horizontal', 0),
    'MX_AX_Backhand': ('AX', 'standing melee attack backhand', 0),
    'MX_AX_Downward': ('AX', 'standing melee attack downward', 0),
    'MX_AX_Spin': ('AX', 'standing melee attack 360 high', 0),
    'MX_AX_Combo': ('AX', 'standing melee combo attack ver. 3', 0),
    'MX_AX_Gut': ('AX', 'standing react large gut', 0),
    'MX_AX_ReactL': ('AX', 'standing react large from left', 0),
    'MX_AX_ReactR': ('AX', 'standing react large from right', 0),
    'MX_AX_Battlecry': ('AX', 'standing taunt battlecry', 0),
    'MX_AX_CrouchIdle': ('AX', 'crouch idle', 1),
    # bow
    'MX_BW_Idle': ('BW', 'standing idle 01', 1),
    'MX_BW_Aim': ('BW', 'standing aim overdraw', 1),
    'MX_BW_Walk': ('BW', 'standing walk forward', 1),
    'MX_BW_WalkBack': ('BW', 'standing walk back', 1),
    'MX_BW_WalkL': ('BW', 'standing walk left', 1),
    'MX_BW_WalkR': ('BW', 'standing walk right', 1),
    'MX_BW_Run': ('BW', 'standing run forward', 1),
    'MX_BW_RunBack': ('BW', 'standing run back', 1),
    'MX_BW_RunL': ('BW', 'standing run left', 1),
    'MX_BW_RunR': ('BW', 'standing run right', 1),
    'MX_BW_Shoot': ('BW', 'standing aim recoil', 0),
    'MX_BW_Death': ('BW', 'standing death backward 01', 0),
    # zombies
    'MX_ZB_Idle': ('ZS', 'zombie idle', 1),
    'MX_ZB_Walk': ('ZN', 'walking', 1),
    'MX_ZB_Run': ('ZS', 'zombie run', 1),
    'MX_ZB_Attack': ('ZS', 'zombie attack', 0),
    'MX_ZB_Punch': ('ZN', 'zombie punching', 0),
    'MX_ZB_Hit': ('ZN', 'zombie reaction hit', 0),
    'MX_ZB_Hit2': ('ZN', 'zombie reaction hit (2)', 0),
    'MX_ZB_StandUp': ('ZN', 'zombie stand up', 0),
    'MX_ZB_Death': ('ZS', 'zombie death', 0),
    'MX_ZB_Scream': ('ZS', 'zombie scream', 0),
    # the crawler: a ghoul that runs on all fours and snaps
    'MX_CRW_Run': ('ZS', 'running crawl', 1),
    'MX_CRW_Bite': ('ZS', 'zombie biting (2)', 1),
    # creatures
    'MX_CR_Idle': ('CR', 'mutant idle (2)', 1),
    'MX_CR_Breath': ('CR', 'mutant breathing idle', 1),
    'MX_CR_Walk': ('CR', 'mutant walking', 1),
    'MX_CR_Run': ('CR', 'mutant run', 1),
    'MX_CR_Swipe': ('CR', 'mutant swiping', 0),
    'MX_CR_Punch': ('CR', 'mutant punch', 0),
    'MX_CR_JumpAttack': ('CR', 'mutant jump attack', 0),
    'MX_CR_Roar': ('CR', 'mutant roaring', 0),
    'MX_CR_Death': ('CR', 'mutant dying', 0),
    # single downloads (Extra, Dec 2026): knocked off the feet and back up, the archer's turns, a 180 on the spot,
    # a walk from a stand, the shield-bearer's 180 out of a run
    'MX_KD_Fall': ('EX', 'falling down', 0),
    'MX_KD_Back': ('EX', 'knocked out', 0),
    'MX_KD_Front': ('EX', 'knocked down', 0),
    'MX_KD_GetUp': ('EX', 'getting up', 0),
    'MX_KD_GetUpBack': ('EX', 'getting up (1)', 0),
    'MX_KD_GetUpFront': ('EX', 'getting up (2)', 0),
    'MX_BW_TurnL': ('EX', 'standing turn 90 left', 1),
    'MX_BW_TurnR': ('EX', 'standing turn 90 right', 1),
    'MX_Turn180': ('EX', 'right turn', 0),
    'MX_WalkStart': ('EX', 'start walking', 0),
    'MX_SS_RunPivot': ('EX', 'sword and shield 180 turn (run)', 0),
    # faster captured runs, so a hero at full pace plays a run at its own speed instead of a slow one sped up
    'MX_RunStd': ('EX', 'standard run', 1),
    'MX_RunMed': ('EX', 'medium run', 1),
    'MX_RunFast': ('EX', 'fast run', 1),
    'MX_Sprint': ('EX', 'sprint', 1),
}

# reactions every humanoid style falls back to
H = {
    'Hit_Chest': 'MX_ReactFront', 'Hit_Head': 'MX_ReactHead', 'Hit_Knockback': 'MX_ReactLarge',
    'Death01': 'MX_DeathBack', 'Roll': 'MX_DiveRoll', 'Crouch_Idle_Loop': 'MX_CrouchIdle', 'Crouch_Fwd_Loop': 'MX_CrouchWalk',
    # by where the blow came from (CharacterRig.Struck / Fall): pushed away from it, falling away from it
    'Hit_Front': 'MX_ReactFront', 'Hit_Back': 'MX_HitBack', 'Hit_Left': 'MX_ReactLeft', 'Hit_Right': 'MX_HitRight',
    'HitBig_Front': 'MX_ReactLarge', 'HitBig_Back': 'MX_BigBack', 'HitBig_Left': 'MX_BigLeft', 'HitBig_Right': 'MX_BigRight',
    'Death_Front': 'MX_DeathBack', 'Death_Front2': 'MX_BW_Death', 'Death_Back': 'MX_DeathFwd', 'Death_Back2': 'MX_DeathFwd2',
    'Death_Left': 'MX_DeathRight', 'Death_Right': 'MX_DeathLeft',
    'Turn_L_Loop': 'MX_TurnL', 'Turn_R_Loop': 'MX_TurnR', 'Run_Stop': 'MX_RunStop',
    'Dodge_Back': 'MX_DodgeBack', 'Dodge_Left': 'MX_DodgeL', 'Dodge_Right': 'MX_DodgeR',
    # knocked off the feet (falling back / onto the back / onto the face) and the matching way back up
    'Knock_Fall': 'MX_KD_Fall', 'Knock_Back': 'MX_KD_Back', 'Knock_Front': 'MX_KD_Front',
    'GetUp_Fall': 'MX_KD_GetUp', 'GetUp_Back': 'MX_KD_GetUpBack', 'GetUp_Front': 'MX_KD_GetUpFront',
    # footwork: a half-turn out of a run, a half-turn on the spot, the first steps of a walk
    'Pivot_180': 'MX_RunPivot', 'Turn_180': 'MX_Turn180', 'Walk_Start': 'MX_WalkStart',
    # full-pace running between the style's own (slower) run and the sprint
    'Run_Fast_Loop': 'MX_RunStd',
}
MG_LOCO = {
    'Walk_Fwd_Loop': 'MX_MG_Walk', 'Walk_Bwd_Loop': 'MX_MG_WalkBack', 'Walk_L_Loop': 'MX_MG_WalkL', 'Walk_R_Loop': 'MX_MG_WalkR',
    'Run_Bwd_Loop': 'MX_MG_RunBack', 'Run_L_Loop': 'MX_MG_RunL', 'Run_R_Loop': 'MX_MG_RunR',
    'Jog_Fwd_Loop': 'MX_MG_Run', 'Sprint_Loop': 'MX_MG_Sprint', 'Sprint_Shield_Loop': 'MX_MG_Run', 'Walk_Formal_Loop': 'MX_MG_Walk',
    'Walk_Fwd_L_Loop': '', 'Walk_Fwd_R_Loop': '', 'Walk_Bwd_L_Loop': '', 'Walk_Bwd_R_Loop': '',
}
# running diagonals (the walking ones stay a blend of the two straight walks), a start from a stand, a 180 out of a run
DIAG = {'Run_Fwd_L_Loop': 'MX_JogFL', 'Run_Fwd_R_Loop': 'MX_JogFR', 'Run_Bwd_L_Loop': 'MX_JogBL', 'Run_Bwd_R_Loop': 'MX_JogBR',
        'Run_Start': 'MX_RunStart'}
DIAG.update({'Land_Run': 'MX_LandRun', 'Land_Idle': 'MX_LandIdle', 'Step_Up': 'MX_StepUp', 'Step_Down': 'MX_StepDown',
             'Step_Down_Run': 'MX_StepDownRun', 'Walk_Stop': 'MX_WalkStop',
             # a real combat roll, throws and captured spell casts for the skills
             'Roll': 'MX_Roll', 'OverhandThrow': 'MX_Throw', 'Cast_Fireball': 'MX_CastThrow', 'Cast_Ground': 'MX_MG_Area2',
             'Cast_Meteor': 'MX_MG_Clap', 'Cast_Heal': 'MX_Heal', 'Cast_Ward': 'MX_WideCast', 'Cast_Summon': 'MX_Summon'})
# standing about out of a fight: relaxed, arms down (the UAL lantern/arms-folded idles hold things the heroes don't)
DIAG.update({'Calm_Idle_Loop': 'MX_UN_Fidget1', 'Idle_Lantern_Loop': 'MX_UN_Fidget1', 'Idle_FoldArms_Loop': 'MX_UN_Fidget2',
             'Idle_Talking_Loop': 'MX_UN_Fidget1', 'Mining_Loop': 'MX_UN_Fidget1', 'Interact': 'MX_CrouchIdle'})
# styles that only walk forward (zombies, creatures): no side or back steps - the rig turns them to walk where they go
NOSTRAFE = {k: '' for k in [p + d for p in ('Walk_', 'Run_', 'Zombie_Walk_', 'Zombie_Run_')
                             for d in ('L_Loop', 'R_Loop', 'Bwd_Loop', 'Fwd_L_Loop', 'Fwd_R_Loop', 'Bwd_L_Loop', 'Bwd_R_Loop')]}
H2 = dict(H, **DIAG)
UNF = {'Idle_Fidget_A': 'MX_UN_Fidget1', 'Idle_Fidget_B': 'MX_UN_Fidget2'}
# one-handed weapon held low (axe pack): daggers walk and run like this too (the magic pack's walks raise a spell hand)
AX_LOCO = {
    'Walk_Fwd_Loop': 'MX_AX_Walk', 'Walk_Bwd_Loop': 'MX_AX_WalkBack', 'Walk_L_Loop': 'MX_AX_WalkL', 'Walk_R_Loop': 'MX_AX_WalkR',
    'Run_Bwd_Loop': 'MX_AX_RunBack', 'Jog_Fwd_Loop': 'MX_AX_Run', 'Sprint_Loop': 'MX_MG_Sprint', 'Sprint_Shield_Loop': 'MX_AX_Run',
    'Walk_Formal_Loop': 'MX_AX_Walk', 'Run_L_Loop': 'MX_JogL', 'Run_R_Loop': 'MX_JogR',
    'Walk_Fwd_L_Loop': '', 'Walk_Fwd_R_Loop': '', 'Walk_Bwd_L_Loop': '', 'Walk_Bwd_R_Loop': '',
}
S = {
    'Shield': dict(H2, **{
        'Idle_Fidget_A': 'MX_SS_Fidget1', 'Idle_Fidget_B': 'MX_SS_Fidget2', 'Boss_Roar': 'MX_SS_PowerUp', 'Boss_Cast': 'MX_SS_PowerUp', 'Boss_Move': 'MX_AX_Thump', 'Boss_Slam': 'MX_SS_Leap',
        'Idle_Loop': 'MX_SS_Idle', 'Sword_Idle': 'MX_SS_Idle', 'Idle_Shield_Loop': 'MX_SS_IdleCalm', 'Guard_Loop': 'MX_SS_BlockIdle',
        'Walk_Fwd_Loop': 'MX_SS_Walk', 'Walk_Bwd_Loop': 'MX_SS_WalkBack', 'Walk_L_Loop': 'MX_SS_StrafeL', 'Walk_R_Loop': 'MX_SS_StrafeR',
        'Run_L_Loop': 'MX_SS_RunL', 'Run_R_Loop': 'MX_SS_RunR', 'Run_Bwd_Loop': 'MX_SS_RunBack',
        'Jog_Fwd_Loop': 'MX_SS_Run', 'Sprint_Loop': 'MX_RunFast', 'Sprint_Shield_Loop': 'MX_SS_Run', 'Walk_Formal_Loop': 'MX_SS_Walk',
        'Walk_Fwd_L_Loop': '', 'Walk_Fwd_R_Loop': '', 'Walk_Bwd_L_Loop': '', 'Walk_Bwd_R_Loop': '',
        'Sword_Heavy_A': 'MX_SS_Slash', 'Sword_Heavy_B': 'MX_SS_Slash3', 'Sword_Heavy_C': 'MX_SS_Slash5', 'Sword_Attack': 'MX_SS_Attack4',
        'Sword_GroundPound': 'MX_SS_Leap', 'Shield_OneShot': 'MX_SS_Block', 'Shield_Dash': 'MX_SS_Block', 'Sword_Dash': 'MX_SS_Run',
        'Sword_Regular_A': 'MX_SS_Slash', 'Sword_Regular_B': 'MX_SS_Slash3', 'Sword_Block': 'MX_SS_Block', 'Flourish_Knight': 'MX_SS_PowerUp',
        'Hit_Chest': 'MX_SS_Impact', 'Hit_Head': 'MX_SS_Impact2', 'Hit_Knockback': 'MX_SS_Impact3', 'Death01': 'MX_SS_Death',
        'Crouch_Idle_Loop': 'MX_SS_CrouchIdle', 'Turn_L_Loop': 'MX_SS_TurnL', 'Turn_R_Loop': 'MX_SS_TurnR', 'Pivot_180': 'MX_SS_RunPivot', 'Walk_Pivot_180': 'MX_SS_Pivot', 'Hit_Front': 'MX_SS_Impact', 'Death_Front': 'MX_SS_Death', 'Death_Back2': 'MX_SS_Death2',
    }),
    'Magic': dict(H2, **MG_LOCO, **{
        **UNF, 'Boss_Roar': 'MX_MG_Channel', 'Boss_Cast': 'MX_MG_Channel', 'Boss_Slam': 'MX_MG_Area', 'Boss_Move': 'MX_MG_Cast2H',
        'Idle_Loop': 'MX_MG_Idle', 'Sword_Idle': 'MX_MG_Idle', 'Zombie_Idle_Loop': 'MX_MG_Idle', 'Spell_Simple_Idle_Loop': 'MX_MG_Idle2', 'Idle_Shield_Loop': 'MX_MG_Idle',
        'Spell_Simple_Shoot': 'MX_MG_Cast1H', 'OverhandThrow': 'MX_MG_Cast2H', 'Flourish_Pyro': 'MX_WideCast',
        'Cast_A': 'MX_MG_Cast1H', 'Cast_B': 'MX_MG_Atk1H2', 'Cast_C': 'MX_MG_Atk1H3',
        'Hit_Head': 'MX_ReactLeft',
    }),
    'Rogue': dict(H2, **AX_LOCO, **{
        **UNF, 'Boss_Roar': 'MX_AX_Battlecry', 'Boss_Slam': '',
        'Idle_Loop': 'MX_DG_Idle', 'Sword_Idle': 'MX_DG_Idle', 'Hit_Head': 'MX_ReactLeft', 'Calm_Idle_Loop': 'MX_UN_Fidget2',
        'Sword_Light_A': 'MX_DG_Stab1', 'Sword_Light_B': 'MX_DG_Stab2', 'Sword_Light_C': 'MX_DG_Stab3', 'Sword_Light_D': 'MX_DG_Double',
        'Sword_Dash': 'MX_DG_Stab1', 'Sword_Light_Combo': 'MX_AX_Spin', 'Punch_Jab': 'MX_DG_Stab2',
        'Sword_Regular_A': 'MX_AX_Spin', 'Sword_Regular_B': 'MX_AX_Spin',
        'Sword_UpperCut': 'MX_DG_Stab3',
    }),
    'Axe': dict(H2, **{
        'Idle_Fidget_A': 'MX_AX_Fidget1', 'Idle_Fidget_B': 'MX_AX_Fidget2', 'Boss_Roar': 'MX_AX_Battlecry', 'Boss_Move': 'MX_GS_Spin', 'Boss_Slam': 'MX_GS_JumpAtk', 'Boss_Cast': 'MX_GS_Cast',
        'Idle_Loop': 'MX_AX_Idle', 'Sword_Idle': 'MX_AX_Idle',
        'Walk_Fwd_Loop': 'MX_AX_Walk', 'Walk_Bwd_Loop': 'MX_AX_WalkBack', 'Walk_L_Loop': 'MX_AX_WalkL', 'Walk_R_Loop': 'MX_AX_WalkR',
        'Run_Bwd_Loop': 'MX_AX_RunBack', 'Jog_Fwd_Loop': 'MX_AX_Run', 'Sprint_Loop': 'MX_MG_Sprint', 'Sprint_Shield_Loop': 'MX_AX_Run',
        'Walk_Formal_Loop': 'MX_AX_Walk',
        'Walk_Fwd_L_Loop': '', 'Walk_Fwd_R_Loop': '', 'Walk_Bwd_L_Loop': '', 'Walk_Bwd_R_Loop': '',
        'Sword_Regular_A': 'MX_AX_Horizontal', 'Sword_Regular_B': 'MX_AX_Backhand', 'Sword_Regular_C': 'MX_AX_Downward',
        'Sword_Heavy_D': 'MX_AX_Spin', 'Sword_Heavy_B': 'MX_AX_Combo', 'Sword_Attack': 'MX_AX_Horizontal', 'Idle_Rail_Call': 'MX_AX_Battlecry',
        'Hit_Chest': 'MX_AX_Gut', 'Hit_Head': 'MX_AX_ReactL', 'Hit_Knockback': 'MX_AX_ReactR', 'Crouch_Idle_Loop': 'MX_AX_CrouchIdle',
        'Hit_Front': 'MX_AX_Gut', 'Hit_Left': 'MX_AX_ReactL', 'Hit_Right': 'MX_AX_ReactR',
        'Sword_Light_A': 'MX_AX_Horizontal', 'Sword_Light_B': 'MX_AX_Backhand', 'Sword_Light_C': 'MX_AX_Downward',
        'Sword_Heavy_A': 'MX_AX_Downward', 'Sword_Heavy_C': 'MX_AX_Combo', 'Idle_FoldArms_Loop': 'MX_AX_Idle',
        'Idle_Shield_Loop': 'MX_AX_Idle', 'Sword_Dash': 'MX_AX_Run',
        'Turn_L_Loop': 'MX_AX_TurnL', 'Turn_R_Loop': 'MX_AX_TurnR',
    }),
    'Bow': dict(H2, **{
        'Boss_Roar': '', 'Boss_Slam': '',
        'Idle_Fidget_A': 'MX_BW_Fidget1', 'Idle_Fidget_B': 'MX_BW_Fidget2', 'Turn_L_Loop': 'MX_BW_TurnL', 'Turn_R_Loop': 'MX_BW_TurnR',
        'Idle_Loop': 'MX_BW_Idle', 'Sword_Idle': 'MX_BW_Idle', 'Zombie_Idle_Loop': 'MX_BW_Idle', 'Bow_Aim_Neutral': 'MX_BW_Aim',
        'Walk_Fwd_Loop': 'MX_BW_Walk', 'Walk_Bwd_Loop': 'MX_BW_WalkBack', 'Walk_L_Loop': 'MX_BW_WalkL', 'Walk_R_Loop': 'MX_BW_WalkR',
        'Run_Bwd_Loop': 'MX_BW_RunBack', 'Run_L_Loop': 'MX_BW_RunL', 'Run_R_Loop': 'MX_BW_RunR',
        'Jog_Fwd_Loop': 'MX_BW_Run', 'Sprint_Loop': 'MX_RunFast', 'Sprint_Shield_Loop': 'MX_BW_Run', 'Walk_Formal_Loop': 'MX_BW_Walk',
        'Zombie_Walk_Fwd_Loop': 'MX_BW_Walk', 'Zombie_Run_Fwd_Loop': 'MX_BW_Run',
        'Zombie_Walk_L_Loop': 'MX_BW_WalkL', 'Zombie_Walk_R_Loop': 'MX_BW_WalkR', 'Zombie_Walk_Bwd_Loop': 'MX_BW_WalkBack',
        'Zombie_Walk_Fwd_L_Loop': '', 'Zombie_Walk_Fwd_R_Loop': '', 'Zombie_Walk_Bwd_L_Loop': '', 'Zombie_Walk_Bwd_R_Loop': '',
        'Zombie_Run_L_Loop': 'MX_BW_RunL', 'Zombie_Run_R_Loop': 'MX_BW_RunR', 'Zombie_Run_Bwd_Loop': 'MX_BW_RunBack',
        'Zombie_Run_Fwd_L_Loop': '', 'Zombie_Run_Fwd_R_Loop': '', 'Zombie_Run_Bwd_L_Loop': '', 'Zombie_Run_Bwd_R_Loop': '',
        'Zombie_Spawn': '',
        'Walk_Fwd_L_Loop': '', 'Walk_Fwd_R_Loop': '', 'Walk_Bwd_L_Loop': '', 'Walk_Bwd_R_Loop': '',
        'Bow_Shoot': 'MX_BW_Shoot', 'Death01': 'MX_BW_Death', 'Hit_Head': 'MX_ReactHead', 'Death_Front': 'MX_BW_Death', 'Death_Front2': 'MX_DeathBack',
    }),
    'Zombie': dict(H, **NOSTRAFE, **{
        'Run_Fast_Loop': '',
        'Boss_Roar': 'MX_ZB_Scream', 'Boss_Slam': 'MX_ZB_Attack', 'Boss_Move': 'MX_ZB_Bite', 'Boss_Cast': 'MX_ZB_Scream',
        'Zombie_Idle_Loop': 'MX_ZB_Idle', 'Idle_Loop': 'MX_ZB_Idle', 'Sword_Idle': 'MX_ZB_Idle', 'Idle_Shield_Loop': 'MX_ZB_Idle',
        'Spell_Simple_Idle_Loop': 'MX_ZB_Idle', 'Crouch_Idle_Loop': 'MX_ZB_Idle',
        'Zombie_Walk_Fwd_Loop': 'MX_ZB_Walk', 'Walk_Fwd_Loop': 'MX_ZB_Walk', 'Walk_Formal_Loop': 'MX_ZB_Walk', 'Crouch_Fwd_Loop': 'MX_ZB_Walk',
        'Zombie_Run_Fwd_Loop': 'MX_ZB_Run', 'Jog_Fwd_Loop': 'MX_ZB_Run', 'Sprint_Loop': 'MX_ZB_Run', 'Sprint_Shield_Loop': 'MX_ZB_Run',
        'Zombie_Scratch': 'MX_ZB_Attack', 'Zombie_Bite': 'MX_ZB_Punch', 'Sword_Regular_A': 'MX_ZB_Attack', 'Sword_Regular_B': 'MX_ZB_Punch',
        'Sword_Attack': 'MX_ZB_Attack', 'Zombie_Spawn': 'MX_ZB_StandUp', 'OverhandThrow': 'MX_ZB_Attack', 'MonsterTransformation': 'MX_ZB_Scream',
        'Hit_Chest': 'MX_ZB_Hit', 'Hit_Head': 'MX_ZB_Hit', 'Hit_Knockback': 'MX_ZB_Hit2', 'Death01': 'MX_ZB_Death', 'Roll': '',
        'Hit_Front': 'MX_ZB_Hit', 'Hit_Back': 'MX_ZB_Hit', 'Hit_Left': 'MX_ZB_Hit', 'Hit_Right': 'MX_ZB_Hit',
        'HitBig_Front': 'MX_ZB_Hit2', 'HitBig_Back': 'MX_ZB_Hit2', 'HitBig_Left': 'MX_ZB_Hit2', 'HitBig_Right': 'MX_ZB_Hit2',
        'Death_Front': 'MX_ZB_Death', 'Death_Front2': 'MX_ZB_Death', 'Death_Back': 'MX_ZB_Dying', 'Death_Back2': 'MX_ZB_Dying',
        'Death_Left': 'MX_ZB_Death', 'Death_Right': 'MX_ZB_Dying',
        'Attack_A': 'MX_ZB_Attack', 'Attack_B': 'MX_ZB_Punch', 'Attack_C': 'MX_ZB_Kick', 'Attack_D': 'MX_ZB_Bite',
        'Turn_R_Loop': 'MX_ZB_TurnR', 'Turn_L_Loop': '', 'Run_Stop': '', 'Dodge_Back': '', 'Dodge_Left': '', 'Dodge_Right': '',
        'Pivot_180': '', 'Turn_180': '', 'Walk_Start': '',
    }),
    # on all fours: one run, one snapping bite (also its idle); hits are only flinches, deaths ragdoll
    'Crawler': dict({k: '' for k in H}, **NOSTRAFE, **{
        'Idle_Loop': 'MX_CRW_Bite', 'Sword_Idle': 'MX_CRW_Bite', 'Zombie_Idle_Loop': 'MX_CRW_Bite', 'Calm_Idle_Loop': 'MX_CRW_Bite',
        'Idle_Shield_Loop': 'MX_CRW_Bite', 'Crouch_Idle_Loop': 'MX_CRW_Bite',
        'Walk_Fwd_Loop': 'MX_CRW_Run', 'Jog_Fwd_Loop': 'MX_CRW_Run', 'Sprint_Loop': 'MX_CRW_Run', 'Sprint_Shield_Loop': 'MX_CRW_Run',
        'Zombie_Walk_Fwd_Loop': 'MX_CRW_Run', 'Zombie_Run_Fwd_Loop': 'MX_CRW_Run', 'Crouch_Fwd_Loop': 'MX_CRW_Run', 'Walk_Formal_Loop': 'MX_CRW_Run',
        'Attack_A': 'MX_CRW_Bite', 'Sword_Attack': 'MX_CRW_Bite', 'Zombie_Scratch': 'MX_CRW_Bite', 'Zombie_Bite': 'MX_CRW_Bite',
        'Zombie_Spawn': '', 'Death01': '', 'Turn_L_Loop': '', 'Turn_R_Loop': '', 'Run_Stop': '', 'Roll': '',
        'Dodge_Back': '', 'Dodge_Left': '', 'Dodge_Right': '', 'Run_Start': '', 'Walk_Stop': '', 'Land_Idle': '', 'Land_Run': '',
        'Step_Up': '', 'Step_Down': '', 'Step_Down_Run': '', 'Pivot_180': '', 'Interact': '',
        'Boss_Roar': '', 'Boss_Slam': '', 'Sword_Light_A': 'MX_CRW_Bite', 'Sword_Light_A_Rec': '',
    }),
    'Creature': dict(H, **NOSTRAFE, **{
        'Run_Fast_Loop': '',
        'Boss_Roar': 'MX_CR_Roar', 'Boss_Slam': 'MX_CR_JumpAttack', 'Boss_Move': 'MX_CR_Leap', 'Boss_Cast': 'MX_CR_Roar',
        'Idle_Loop': 'MX_CR_Idle', 'Sword_Idle': 'MX_CR_Breath', 'Idle_Shield_Loop': 'MX_CR_Breath', 'Zombie_Idle_Loop': 'MX_CR_Breath',
        'Crouch_Idle_Loop': 'MX_CR_Breath',
        'Walk_Fwd_Loop': 'MX_CR_Walk', 'Walk_Formal_Loop': 'MX_CR_Walk', 'Zombie_Walk_Fwd_Loop': 'MX_CR_Walk', 'Crouch_Fwd_Loop': 'MX_CR_Walk',
        'Jog_Fwd_Loop': 'MX_CR_Run', 'Sprint_Loop': 'MX_CR_Run', 'Sprint_Shield_Loop': 'MX_CR_Run', 'Zombie_Run_Fwd_Loop': 'MX_CR_Run',
        'Sword_Attack': 'MX_CR_Swipe', 'Sword_Regular_A': 'MX_CR_Swipe', 'Sword_Regular_B': 'MX_CR_Punch', 'Sword_Heavy_Combo': 'MX_CR_Punch',
        'Sword_GroundPound': 'MX_CR_JumpAttack', 'MonsterTransformation': 'MX_CR_Roar',
        'Sword_Dash': 'MX_CR_Leap', 'Sword_Heavy_A': 'MX_CR_Swipe', 'Sword_Heavy_B': 'MX_CR_Punch', 'Idle_FoldArms_Loop': 'MX_CR_Breath', 'Melee_Hook': 'MX_CR_Punch', 'Melee_Uppercut': 'MX_CR_Swipe', 'Death01': 'MX_CR_Death', 'Roll': '',
        'Death_Front': 'MX_CR_Death', 'Death_Front2': 'MX_CR_Death', 'Death_Back': 'MX_CR_Death', 'Death_Back2': 'MX_CR_Death',
        'Death_Left': 'MX_CR_Death', 'Death_Right': 'MX_CR_Death',
        'Attack_A': 'MX_CR_Swipe', 'Attack_B': 'MX_CR_Punch', 'Attack_C': 'MX_CR_Leap',
        'Turn_L_Loop': 'MX_CR_TurnL', 'Turn_R_Loop': 'MX_CR_TurnR', 'Run_Stop': '', 'Dodge_Back': '', 'Dodge_Left': '', 'Dodge_Right': '',
        'Pivot_180': '', 'Turn_180': '', 'Walk_Start': '',
    }),
}

dst = os.path.join(proj, 'Assets/AshenCrown/Resources/Art/Mixamo/Anims')
os.makedirs(dst, exist_ok=True)
copy = packs != '-'   # '-': the clips are already in the project, only regenerate MixamoStyles.cs
if copy:
    for f in os.listdir(dst):
        os.remove(os.path.join(dst, f))
loops = []
for name, (pk, stem, loop) in C.items():
    if copy:
        src = os.path.join(packs, P[pk], stem + '.fbx')
        assert os.path.exists(src), src
        shutil.copyfile(src, os.path.join(dst, name + '.fbx'))
    else:
        assert os.path.exists(os.path.join(dst, name + '.fbx')), name
    if loop: loops.append(name)
used = {v for s in S.values() for v in s.values() if v}
missing = used - set(C)
assert not missing, missing
unused = set(C) - used
print('clips', len(C), 'unused', sorted(unused))


def cs(s): return '"' + s.replace('"', '\\"') + '"'


out = ['// Generated by Tools/Assets/mx_map.py: which Mixamo clip each style plays for the game\'s clip names.',
       '// An empty string means "this style has no clip for that" (e.g. no diagonal walks: the rig blends the',
       '// two neighbouring directions instead). Names not listed fall back to the UAL clip, retargeted.',
       'using System.Collections.Generic;', '', 'namespace AshenCrown', '{', '    public static class MixamoStyles', '    {',
       '        public static readonly HashSet<string> Loops = new HashSet<string> { ' + ', '.join(cs(x) for x in sorted(loops)) + ' };', '',
       '        public static readonly Dictionary<string, Dictionary<string, string>> Map = new Dictionary<string, Dictionary<string, string>>', '        {']
for sname, m in S.items():
    out.append(f'            [{cs(sname)}] = new Dictionary<string, string>')
    out.append('            {')
    items = sorted(m.items())
    for i in range(0, len(items), 3):
        out.append('                ' + ' '.join(f'[{cs(k)}] = {cs(v)},' for k, v in items[i:i + 3]))
    out.append('            },')
out += ['        };', '']
# true travel speed of each moving loop (root travel in the source file, m/s): the planted-foot measure on the probe
# misreads guarded and shuffling walks
sp = []
for name, (pk, stem, loop) in C.items():
    m = meas.get(P[pk] + '/' + stem + '.fbx', {})
    spd = m.get('speed', 0)
    if m.get('hip0') and m['hip0'] < 0.3: spd = round(spd * 0.95 / m['hip0'], 2)
    if loop and spd > 0.3:
        sp.append((name, spd))
UNBAKED = ['MX_BW_TurnL', 'MX_BW_TurnR', 'MX_Turn180', 'MX_SS_RunPivot', 'MX_TurnL', 'MX_TurnR', 'MX_SS_TurnL', 'MX_SS_TurnR', 'MX_AX_TurnL', 'MX_AX_TurnR', 'MX_ZB_TurnR', 'MX_CR_TurnL', 'MX_CR_TurnR', 'MX_SS_Pivot', 'MX_RunStop', 'MX_RunStart', 'MX_RunPivot']
out.append('        /// <summary>Clips whose turning is left out of the pose (the game turns the body; the clip gives the footwork).</summary>')
out.append('        public static readonly HashSet<string> Unbaked = new HashSet<string> { ' + ', '.join(cs(x) for x in UNBAKED) + ' };')
out.append('')
START = {'MX_KD_Back': 0.3, 'MX_KD_GetUp': 0.3, 'MX_KD_GetUpBack': 0.35, 'MX_KD_GetUpFront': 0.22, 'MX_Roll': 0.38, 'MX_CastThrow': 0.64, 'MX_Heal': 0.53, 'MX_WideCast': 0.04, 'MX_Summon': 0.09, 'MX_MG_Area2': 0.40,
         'MX_MG_Clap': 0.45, 'MX_Throw': 0.19}
out.append('        /// <summary>Where (0..1 of the clip) a one-shot starts: the roll itself, the cast gesture, not the lead-in.</summary>')
out.append('        public static readonly Dictionary<string, float> Start = new Dictionary<string, float> { ' + ', '.join(f'[{cs(k)}] = {v}f' for k, v in START.items()) + ' };')
out.append('')
out.append('        /// <summary>How far each turning clip turns (degrees), to step at the body\'s turning speed.</summary>')
out.append('        public static readonly Dictionary<string, float> TurnDeg = new Dictionary<string, float>')
out.append('        {')
tl = []
for name in UNBAKED:
    pk, stem, loop = C[name]
    m = meas.get(P[pk] + '/' + stem + '.fbx', {})
    tl.append(f'[{cs(name)}] = {max(30, abs(m.get("turn", 90)))}f,')
for i in range(0, len(tl), 4): out.append('            ' + ' '.join(tl[i:i + 4]))
out.append('        };')
out.append('')
out.append('        public static readonly Dictionary<string, float> Speed = new Dictionary<string, float>')
out.append('        {')
for i in range(0, len(sp), 4):
    out.append('            ' + ' '.join(f'[{cs(k)}] = {v}f,' for k, v in sp[i:i + 4]))
out += ['        };', '    }', '}', '']
open(os.path.join(proj, 'Assets/AshenCrown/Scripts/Actors/MixamoStyles.cs'), 'w').write('\n'.join(out))

# measured facts for the notes
for name, (pk, stem, loop) in C.items():
    m = meas.get(P[pk] + '/' + stem + '.fbx', {})
    print(f"{name:18} {m.get('dur')}s speed {m.get('speed')} dir {m.get('dir')} turn {m.get('turn')}")
