extends SceneTree
# A one-way local feed. Only the public initial totals and events since reload.
var scene
var mp=false
var m
var r
var gun_button
var exam
var loader
var users=[]
var mine
var scan=0.0
var last_tray=0
var tray_size=0
var tray_time=0.0
var show_time=0.0
var edges={}
var pending=false
var items=[]
var hp=0
var enemy=0
var cap=0
var cut=false
var cuffed=false
var saw=false
var turn=false
var locked=false
var duel=true
var batch=-1
var events=""
var serial=0
var counts="0,0,0"
var remaining=0
var path
var next_write=0
var mode="menu"
# Phone text is consumed only from a newly displayed local dialogue.
# The wire format contains an event offset, a position and a type, never text.
var calls=[]
var table_tags=[]
var used_saw=false
var used_jammer=false
var last_move=""
var solo_phone_ui
var phone_ui
var phone_until=0
var phone_seen=false
var phone_was_visible=false
func stop_phone():
    phone_until=0
    phone_seen=false
    phone_was_visible=false
    phone_ui=null
func read_hint(line):
    var s=line.to_upper()
    for c in [" ","\n","\r","\t",".","。","…","，",",",":","：","　"]:
        s=s.replace(c,"")
    s=s.replace("發","发").replace("彈","弹").replace("實","实")
    var cn=["零","一","二","三","四","五","六","七","八","九","十"]
    var en=["","FIRST","SECOND","THIRD","FOURTH","FIFTH","SIXTH","SEVENTH","EIGHTH","NINTH","TENTH"]
    for i in range(2,11):
        for prefix in ["第"+cn[i]+"发子弹","第"+str(i)+"发子弹","第"+cn[i]+"发","第"+str(i)+"发",en[i]+"SHELL"]:
            if not s.begins_with(prefix): continue
            var tail=s.trim_prefix(prefix)
            if tail in ["实弹","是实弹","LIVE","LIVEROUND"]: return i
            if tail in ["空包弹","空弹","是空包弹","是空弹","BLANK","BLANKROUND"]: return -i
    return 0
func shown(ui):
    if not is_instance_valid(ui) or not (ui is Label) or not ui.is_visible_in_tree() or ui.self_modulate.a<=0.01: return false
    var cur=ui
    while cur is CanvasItem:
        if cur.modulate.a<=0.01 or cur.get_global_transform().determinant()==0: return false
        cur=cur.get_parent()
    return ui.get_global_rect().has_area() and ui.get_global_rect().intersects(ui.get_viewport_rect())
func observe_phone(using_phone,dialogue):
    var started=rising("local_call",using_phone)
    if not started and phone_until==0: return
    if not is_instance_valid(dialogue) or not ("dialogueUI" in dialogue):
        stop_phone()
        return
    var ui=dialogue.dialogueUI
    if started:
        stop_phone()
        phone_ui=ui
        phone_until=Time.get_ticks_msec()+12000
        phone_was_visible=shown(ui)
    if not is_instance_valid(ui) or ui!=phone_ui or Time.get_ticks_msec()>phone_until:
        stop_phone()
        return
    if not shown(ui) or ui.visible_ratio<1.0:
        phone_was_visible=false
        return
    # An existing line at the start cannot count as a new result.
    if phone_was_visible: return
    var hint=read_hint(ui.text)
    if hint==0: return
    if not phone_seen:
        phone_seen=true
        return
    calls.append("@%d:%d"%[events.length(),hint])
    stop_phone()
func local_phone(user,camera,owns_turn):
    if not is_instance_valid(user) or not is_instance_valid(camera) or user.is_spectating or user.cpu_enabled or not owns_turn or not is_instance_valid(user.cam) or user.cam.cam!=camera or not is_instance_valid(user.item_interaction):
        stop_phone()
        return
    var anim=user.item_interaction.animator_items_firstperson
    if not is_instance_valid(anim):
        stop_phone()
        return
    observe_phone(str(anim.current_animation)=="use item id 6 first person",user.dialogue)
func _initialize():
    path=OS.get_environment("LOCALAPPDATA").path_join("BuckshotCoach")
    DirAccess.make_dir_recursive_absolute(path)
    path=path.path_join(str(OS.get_process_id())+".txt")
    call_deferred("boot")
func boot():
    change_scene_to_file(ProjectSettings.get_setting("application/run/main_scene"))
func load_counts(l,b,u):
    stop_phone()
    calls.clear()
    used_saw=false
    used_jammer=false
    last_move=""
    serial+=1
    counts="%d,%d,%d"%[l,b,u]
    remaining=l+b+u
    pending=false
    events=""
func spent(k):
    remaining=max(0,remaining-1)
    used_saw=false
    stop_phone()
    events+="L" if k==1 else ("B" if k==-1 else "?")
    pending=false
func inspect_result(branch):
    pending=false
    var k=kind(branch,mp)
    if k: events+="l" if k==1 else "b"
func flip():
    events+="F"
func _process(dt):
    if is_instance_valid(current_scene):
        if not is_instance_valid(scene) or current_scene!=scene: attach()
        if is_instance_valid(r) and not paused:
            if mp: online(dt)
            else: solo(dt)
    if Time.get_ticks_msec()>=next_write:
        next_write=Time.get_ticks_msec()+240
        var dest=FileAccess.open(path,FileAccess.WRITE)
        if dest:
            var data=[mode,str(serial),counts,events,str(hp),str(enemy),str(cap),str(int(turn)),str(int(locked)),str(int(cut)),str(int(cuffed)),str(int(saw)),str(int(duel)),",".join(items+calls+table_tags+["@phone"]+(["@turn="+phase] if mode=="mp" else [])),"ok"]
            dest.store_string("|".join(data))
            dest.close()
    return false
func _finalize():
    if path: DirAccess.remove_absolute(path)
func rising(key,on):
    var was=edges.get(key,false)
    edges[key]=on
    return on and not was
func kind(branch,online=false):
    if not is_instance_valid(branch): return 0
    var mesh=branch.shell if online else branch.mesh
    if not is_instance_valid(mesh) or mesh.mesh==null: return 0
    for i in mesh.mesh.get_surface_count():
        var mat=mesh.get_active_material(i)
        if not mat: continue
        if online:
            if mat in [branch.mat_live_default,branch.mat_live_colorblind,branch.mat_inspecting_live_default,branch.mat_inspecting_live_colorblind]: return 1
            if mat in [branch.mat_blank_default,branch.mat_blank_colorblind,branch.mat_inspecting_blank_default,branch.mat_inspecting_blank_colorblind]: return -1
        else:
            if mat==branch.mat_live: return 1
            if mat==branch.mat_blank: return -1
    return 0
func attach():
    scene=current_scene
    mp=scene.scene_file_path.ends_with("/mp_main.tscn")
    mode="menu"
    table_tags=[]
    turn=false
    hp=0
    enemy=0
    m=null
    r=null
    users=[]
    mine=null
    edges.clear()
    last_tray=0
    tray_size=0
    tray_time=0
    show_time=0
    scan=0

    batch=-1
    pending=false
    cap=0

    items=[]
    load_counts(0,0,0)
    if mp:
        gun_button=scene.find_child("mp_interaction branch (shotgun)",true,false)
        loader=scene.find_child("shell loader",true,false)
        r=scene.find_child("round manager",true,false)
        if not loader or not r: return
    elif scene.scene_file_path.ends_with("/main.tscn"):
        m=scene.find_child("interaction manager",true,false)
        if not m or not m.has_method("InteractWithGrid"): return
        r=m.shotgun.roundManager
        gun_button=null
        for b in scene.find_children("*","Node",true,false):
            if "interactionAlias" in b and "isGrid" in b and b.interactionAlias=="shotgun":
                gun_button=b
                break
        var phone_node=scene.find_child("burner phone manager",true,false)
        solo_phone_ui=phone_node.dia if is_instance_valid(phone_node) else r.shellSpawner.dialogue
        exam=scene.find_child("shell examine",true,false)
    else: return
    mode="mp" if mp else "solo"
func solo(dt):
    if batch!=r.playerData.currentBatchIndex:
        batch=r.playerData.currentBatchIndex
        cap=0
        load_counts(0,0,0)
    
        pending=false
    if enemy==0 and r.health_opponent>0: cap=0
    hp=r.health_player
    enemy=r.health_opponent
    cap=max(cap,hp,enemy)
    cuffed=r.dealerCuffed and "handcuffs" in r.playerCurrentTurnItemArray
    cut=r.wireIsCut_player
    saw=r.currentShotgunDamage>1
    duel=true
    var tray=r.shellSpawner.spawnedShellObjectArray
    if tray.size()>0 and is_instance_valid(tray[0]):
        var id=tray[0].get_instance_id()
        if id!=last_tray or tray.size()!=tray_size:
            last_tray=id
            tray_size=tray.size()
            tray_time=0.55
            load_counts(0,0,0)
        if tray_time>0:
            tray_time-=dt
            if tray_time<=0:
                var l=0
                var b=0
                for obj in tray:
                    if not is_instance_valid(obj): continue
                    for child in obj.get_children():
                        if "isLive" in child:
                            if child.isLive: l+=1
                            else: b+=1
                if l+b==tray.size(): load_counts(l,b,0)
                else: tray_time=0.15
    for e in r.ejectManagers:
        if rising(e.get_instance_id(),str(e.animator.current_animation).begins_with("eject")):
            spent(kind(e))
    var a=str(m.itemInteraction.animator_playerHands.current_animation)
    observe_phone(a=="player use burner phone",solo_phone_ui)
    if a=="player use magnifier": pending=true
    var d=str(m.itemInteraction.animator_dealerHands.current_animation)
    if rising("flip","inverter" in a or "inverter" in d): flip()
    locked=m.decision.colliderArray[0].collision_layer!=0
    turn=locked or (is_instance_valid(gun_button) and gun_button.interactionAllowed and not gun_button.interactionInvalid)
    table_tags=["@v5"]
    if remaining>0 and enemy>0:
        add_rival(-1,enemy,false,dealer_items(m.itemManager.itemArray_instances_dealer))
    var available=[]
    var taking=false
    for obj in m.itemManager.items_dynamicInteractionArray:
        if is_instance_valid(obj) and obj.interactionAllowed and not obj.interactionInvalid:
            if not obj.isPlayerSide:
                if obj.itemName!="adrenaline": taking=true
                continue
            if obj.itemName in ["handcuffs","handsaw"] and obj.itemName in r.playerCurrentTurnItemArray: continue
            if obj.itemName=="handcuffs" and r.dealerCuffed: continue
            available.append(obj.itemName)
    if taking and not turn and not locked and "adrenaline" in r.playerCurrentTurnItemArray:
        table_tags.append("@stealing")
        turn=true
    if available and not gun_button: turn=true
    items=available
    if locked:
        for obj in m.itemManager.items_dynamicInteractionArray:
            if is_instance_valid(obj) and obj.isPlayerSide and obj is Node3D and obj.is_visible_in_tree(): table_tags.append("@held="+str(obj.itemName))
    if pending and a!="player use magnifier" and turn: inspect_result(exam)
func dealer_items(objects):
    var dealer=[]
    for obj in objects:
        if not visible_item(obj): continue
        for branch in obj.find_children("*","Node",true,false):
            if "itemName" in branch and "isPlayerSide" in branch and "interactionAlias" in branch:
                if not branch.isPlayerSide: dealer.append(str(branch.itemName))
                break
    return dealer
func mp_tray(dt):
    var anim=r.animator_shell_sequence_machine
    var showing=str(anim.current_animation)=="move up" and anim.get_playing_speed()>0
    if rising("show",showing):
        show_time=1.0
        load_counts(0,0,0)
    if show_time<=0: return
    show_time-=dt
    if show_time>0: return
    var l=0
    var b=0
    var u=0
    var public_slots=loader.spawned_instance_array
    if public_slots.is_empty(): public_slots=loader.shell_instance_array
    for slot in public_slots:
        if typeof(slot)!=TYPE_OBJECT or not is_instance_valid(slot) or not (slot is Node): continue
        var branch=slot if "mat_live_default" in slot else slot.find_child("shell branch",true,false)
        if not branch or not branch.shell.is_visible_in_tree(): continue
        match kind(branch,true):
            1: l+=1
            -1: b+=1
            _: u+=1
    if l+b+u>0: load_counts(l,b,u)
    else: events="?"
var phase="unknown"
# The public turn indicator can change before the per-seat flag is updated.
# Match only actual seated players; unassigned sockets are not turns.
func action_phase(user,players,active):
    if not is_instance_valid(user): return "unknown"
    if user.is_spectating or user.cpu_enabled: return "spectator"
    if user.health_current<=0 or user.is_being_revived: return "revive"
    if user.is_holding_shotgun: return "aim"
    # Distribution flags may remain set through the first playable turn.
    # Use them only between public loads, never to mask a loaded turn.
    if remaining==0 and (user.is_holding_item_to_place or user.is_grabbing_items): return "deal"
    if active==user.socket_number and active>=0 and active<=4: return "mine"
    for other in players:
        if typeof(other)!=TYPE_OBJECT or not is_instance_valid(other) or other==user or not ("socket_number" in other): continue
        if other.socket_number==active and other.health_current>0 and not other.is_spectating:
            return "other"
    if user.has_turn: return "mine"
    # On clients where the table indicator is unset, require both the local
    # interaction permission and a selectable weapon.
    var gun=user.shotgun.intbranch_shotgun if is_instance_valid(user.shotgun) else null
    if not is_instance_valid(gun): gun=gun_button
    if is_instance_valid(gun) and gun.interactionAllowed and not gun.interactionInvalid and user.major_permission_enabled and is_instance_valid(user.interaction) and user.interaction.checking and is_instance_valid(user.cursor) and user.cursor.cursor_visible:
        return "controls"
    return "unknown"
# Only consider items already on the table with a visible model.
func visible_item(obj):
    if typeof(obj)!=TYPE_OBJECT or not is_instance_valid(obj) or not (obj is Node3D) or not obj.is_visible_in_tree(): return false
    for mesh in [obj]+obj.find_children("*","MeshInstance3D",true,false):
        if mesh is MeshInstance3D and mesh.is_visible_in_tree() and mesh.transparency<1.0 and mesh.global_transform.basis.determinant()!=0:
            return true
    return false
func add_rival(seat,health,blocked,stock):
    table_tags.append("@rival=%d:%d:%d:%s"%[seat,health,int(blocked),";".join(stock)])
func public_items(player):
    var result=[]
    if not is_instance_valid(player) or remaining<=0: return result
    for obj in player.user_inventory_instance_array:
        if not visible_item(obj): continue
        var branch=obj.find_child("mp_interaction branch",true,false)
        if is_instance_valid(branch) and "itemName" in branch: result.append(str(branch.itemName))
    return result
func online(dt):
    table_tags=["@table","@v5"]
    scan-=dt
    if scan<=0:
        scan=0.5
        users=r.instance_handler.instance_property_array.duplicate() if is_instance_valid(r.instance_handler) else []
        if users.is_empty(): users=scene.find_children("user_properties*","Node",true,false)
        mine=null
        for user in users:
            if typeof(user)==TYPE_OBJECT and is_instance_valid(user) and "cam" in user and is_instance_valid(user.cam) and user.cam.cam==root.get_camera_3d() and user.cam.cam!=null:
                mine=user
    mp_tray(dt)
    var active=-1
    if is_instance_valid(r.game_state) and "MAIN_active_current_turn_socket" in r.game_state:
        active=r.game_state.MAIN_active_current_turn_socket
    phase=action_phase(mine,users,active)
    local_phone(mine,root.get_camera_3d(),phase=="mine")
    enemy=999
    var others=0
    var inverted=false
    for user in users:
        if typeof(user)!=TYPE_OBJECT or not is_instance_valid(user) or not ("health_current" in user): continue
        if user!=mine and user.health_current>0 and not user.is_spectating:
            others+=1
            enemy=min(enemy,user.health_current)
        var e=user.shell_ejection
        if is_instance_valid(e) and rising(e.get_instance_id(),str(e.animator_eject.current_animation)=="eject shell"):
            spent(kind(e.shell_branch,true))
        var it=user.item_interaction
        if not is_instance_valid(it): continue
        var a=str(it.animator_items_firstperson.current_animation) if user==mine else str(it.animator_items_thirdperson.current_animation)
        if "use item id 9 " in a: inverted=true
        if user==mine:
            if "use item id 2 " in a: pending=true
            if a!=last_move:
                if a=="use item id 1 first person": used_saw=true
                if a.begins_with("use item id 3 "): used_jammer=true
                last_move=a
    if rising("flip",inverted): flip()
    duel=others==1
    turn=false
    locked=false
    if phase=="other": used_jammer=false
    cuffed=used_jammer and duel
    cut=false
    saw=used_saw
    items=[]
    if not is_instance_valid(mine) or phase=="spectator":
        hp=0
        pending=false
        return

    if is_instance_valid(r.game_state) and "MAIN_active_turn_order" in r.game_state:
        var direction=str(r.game_state.MAIN_active_turn_order)
        if direction in ["CW","CCW"] and mine.socket_number in [0,1,2,3]:
            table_tags.append("@order=%d:%s"%[mine.socket_number,direction])
    hp=mine.health_current
    cap=mine.health_on_round_start
    turn=phase in ["mine","controls","aim"]
    locked=phase=="aim"
    if pending and turn and not mine.is_interacting_with_item and not "use item id 2 " in str(mine.item_interaction.animator_items_firstperson.current_animation): inspect_result(mine.item_interaction.shell_branch_inspection)
    collect_rivals()
    if turn and not locked and mine.is_stealing_item: table_tags.append("@stealing")
    if not turn and phase!="unknown": return
    collect_table()
func collect_rivals():
    if remaining>0 and phase not in ["spectator","revive","noseat"]:
        for opponent in users:
            if typeof(opponent)!=TYPE_OBJECT or not is_instance_valid(opponent) or opponent==mine or not ("health_current" in opponent) or opponent.health_current<=0 or opponent.is_spectating: continue
            add_rival(opponent.socket_number,opponent.health_current,opponent.is_jammed,public_items(opponent))
            if duel: cuffed=opponent.is_jammed
func collect_table():
    var held=[]
    var enabled=false
    for obj in mine.user_inventory_instance_array:
        if typeof(obj)!=TYPE_OBJECT or not is_instance_valid(obj) or not (obj is Node): continue
        for b in [obj]+obj.find_children("*","Node",true,false):
            if "itemName" in b and "interactionAllowed" in b and "item_id" in b:
                held.append(str(b.itemName))
                if b.interactionAllowed: enabled=true
                if b.interactionAllowed and not b.interactionInvalid:
                    items.append(str(b.itemName))
                break
    if locked:
        for name in held: table_tags.append("@held="+name)
    if not locked:
        if items.is_empty() and not enabled and (not held.is_empty() or last_move.begins_with("use item id ")):
            table_tags.append("@busy")
            for name in held: table_tags.append("@held="+name)
        if "adrenaline" in items:
            for opponent in users:
                if typeof(opponent)!=TYPE_OBJECT or not is_instance_valid(opponent) or opponent==mine or not ("health_current" in opponent) or opponent.health_current<=0 or opponent.is_spectating: continue
                for name in public_items(opponent):
                    if name!="adrenaline": table_tags.append("@take="+name)
    # If the shared indicator has not caught up, confirm with enabled local controls.
    if phase=="unknown" and remaining>0 and not items.is_empty() and mine.major_permission_enabled and is_instance_valid(mine.interaction) and mine.interaction.checking and is_instance_valid(mine.cursor) and mine.cursor.cursor_visible:
        phase="controls"
        turn=true