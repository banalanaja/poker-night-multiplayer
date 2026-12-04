local installation = dofile("PNM_InstallConfig.lua")
local config = installation
local json = dofile("PNM_Json.lua")
local adapter = dofile("PNM_Adapter.lua")
local progress = dofile("PNM_Progress.lua")
local session = dofile("PNM_Session.lua")
local runtime = { loaded=true, turnId=0, sequence=0, lastCommand=0, localSequence=0, activeSeat=nil, street="idle", started=false }
PNM_Runtime = runtime
local names = { Max="max", Strongbad="strongBad", Heavy="heavy", Tycho="tycho", Player="player" }
local seatNames={max="Max",strongBad="Strongbad",heavy="Heavy",tycho="Tycho",player="Player"}
local seatIndices={max=1,strongBad=2,heavy=3,tycho=4,player=5}
local view,inputProxy,currentHand,uiTurn,lastViewSequence,lastVisualTurn,lastReplicaStreet
local recentActions,potAwards,handTotal={}, {}, nil
local lastVisualPots=0
local visualEliminations={}
local original = {}
local function path(name) return config.directory .. "/" .. name end
local function write(name,value)
  local temporary=path(name .. ".tmp")
  local file=io.open(temporary,"wb");if not file then return false end
  local written=file:write(json.encode(value));local closed=file:close()
  if not written or not closed then os.remove(temporary);return false end
  local target=path(name)
  local backup=target .. ".bak"
  for _=1,20 do
    os.remove(backup)
    local moved=os.rename(target,backup)
    if os.rename(temporary,target) then
      os.remove(backup)
      return true
    end
    if moved then os.rename(backup,target) end
    if WaitForNextFrame then WaitForNextFrame() end
  end
  os.remove(temporary)
  return false
end
local function read(name)
  local file=io.open(path(name),"rb");if not file then return nil end
  local text=file:read(65537);file:close()
  if not text or #text>65536 then return nil end
  local ok,result=pcall(json.decode,text);if ok then return result end
end
config=read("session-config.json")
if type(config)~="table" or type(config.sessionId)~="string" then return end
config.directory=installation.directory
local function endRequested()
  return not session.isActive(config.sessionId,read)
end
local function boundedError(value)
  local text=tostring(value or "unknown")
  return #text>240 and text:sub(1,240) or text
end
local function reportStageError(stage,detail)
  local text=boundedError(detail)
  runtime.snapshotFailed=true
  runtime.errorStage=stage
  runtime.errorDetail=text
  if runtime.lastReportedStage~=stage or runtime.lastReportedDetail~=text then
    if write("status.json",{loaded=true,installed=true,progressIsolated=true,snapshotError=true,
      error="runtime_stage_failed",stage=stage,detail=text,sessionId=config.sessionId,role=config.role}) then
      runtime.lastReportedStage=stage
      runtime.lastReportedDetail=text
    end
  end
end
local function guarded(stage,callback)
  local ok,detail=pcall(callback)
  if not ok then reportStageError(stage,detail) end
  return ok
end
if endRequested() then
  local latest=read("session-config.json")
  if type(latest)=="table" and latest.sessionId==config.sessionId then session.clearPrivateFiles(config.directory) end
  return
end
assert(config.role=="host" or config.role=="client","Invalid role")
local function markArrays(frame)
  json.array(frame.public.communityCards);json.array(frame.public.players)
  json.array(frame.public.recentActions);json.array(frame.public.potAwards)
  for _,award in ipairs(frame.public.potAwards) do json.array(award.winners) end
  for _,cards in pairs(frame.holeCards) do json.array(cards) end
  for _,cards in pairs(frame.public.revealedHands) do json.array(cards) end
  if not frame.public.activeSeat then frame.public.activeSeat=json.null end
end
local function snapshot()
  if runtime.ended or endRequested() then return true end
  if not (GameObject and GameObject.GetTable) then return true end
  local gameTable=GameObject:GetTable()
  if not gameTable or not gameTable.players or #gameTable.players~=5 then return true end
  runtime.sequence=runtime.sequence+1
  local frame=adapter.capture(gameTable,{sessionId=config.sessionId,handId=gameTable.handNumber or 0,
    turnId=runtime.turnId,sequence=runtime.sequence,activeSeat=runtime.activeSeat,street=runtime.street,handTotal=handTotal})
  frame.public.recentActions=recentActions
  frame.public.potAwards=potAwards
  frame.public.tournamentWinner=runtime.tournamentWinner
  markArrays(frame)
  if not write("host-frame.json",frame) then
    runtime.snapshotFailed=true
    return nil
  end
  return frame
end
local function disableInput()
  if uiTurn then ChorePlay("ui_player_deactivate.chore") end
  LogicSet("Enable Betting UI",false);uiTurn=nil
end
local function finishSession()
  runtime.ended=true
  local latest=read("session-config.json")
  if type(latest)~="table" or latest.sessionId~=config.sessionId then return end
  local ended=read("end.json")
  -- On an orderly stop the bridge saves the diagnostic summary before removing frames.
  if type(ended)~="table" or ended.sessionId~=config.sessionId then session.clearPrivateFiles(config.directory) end
  write("status.json",{loaded=true,installed=runtime.installed==true,ended=true,sessionId=config.sessionId,role=config.role})
  view=nil
  if runtime.tableReady and SceneIsActive("ui_player.scene") then
    adapter.updateGuestPrivateHand(GameObject:GetTable(),config.localSeat,{})
    disableInput()
  end
end
local function queueLocalAction(self,code)
  if not view then return end
  local winner=view.public.tournamentWinner
  if (winner and winner~=json.null) or runtime.pendingLocalTurn==view.public.turnId
    or view.public.activeSeat~=config.localSeat then return end
  local kind=({[Player.Action.CALL]="call",[Player.Action.FOLD]="fold",[Player.Action.RAISE]="raise"})[code]
  if not kind then return end
  runtime.localSequence=runtime.localSequence+1
  local amount=kind=="raise" and self.betValue or 0
  if kind=="raise" and amount>=self:GetChips() then kind="allIn";amount=0 end
  if write("local-action.json",{sessionId=config.sessionId,handId=view.public.handId,turnId=view.public.turnId,
    sequence=runtime.localSequence,seat=config.localSeat,action=kind,amount=amount}) then
    runtime.pendingLocalTurn=view.public.turnId;disableInput()
  end
end
local function updateInput(gameTable)
  if not runtime.tableReady or not view or not inputProxy or not SceneIsActive("ui_player.scene") then return end
  local own
  for _,player in ipairs(view.public.players) do if player.seat==config.localSeat then own=player end end
  if not own then return end
  inputProxy.chips=own.chips;inputProxy.chipsInPot=own.contribution
  inputProxy.folded=own.folded;inputProxy.allIn=own.allIn
  if config.role=="host" then inputProxy.cHand=gameTable.players[seatIndices[config.localSeat]].cHand end
  HumanPlayerUI_SetPlayer(inputProxy)
  if config.role=="host" and #view.private.cards==2 then
    pcall(adapter.renderPrivateHand,gameTable,config.localSeat,view.private.cards)
  end
  local awards=view.public.potAwards
  local winner=view.public.tournamentWinner
  for seat,name in pairs(seatNames) do
    local label=seat=="max" and "txt_max" or "txt_" .. name
    local suffix=seat==config.localSeat and " [VOCÊ]" or ""
    local eliminated=config.role=="client" and visualEliminations[seat]
    local caption=(eliminated or winner==seat) and name or (view.names[seat] or "Bot") .. " / " .. name
    if config.role=="client" and awards and awards~=json.null then
      local won=adapter.potsWon(awards,seat)
      if #won>0 then suffix=suffix .. " · P" .. table.concat(won,"/P") end
    end
    if eliminated then suffix=suffix .. " [FORA]" end
    if winner==seat then suffix=suffix .. " [CAMPEÃO]" end
    pcall(AgentSetProperty,label,kText,caption .. suffix)
  end
  local active=view.public.activeSeat
  if active~=json.null then pcall(LogicSet,"sActivePlayer",seatNames[active] or "") end
  local allowed=(not winner or winner==json.null) and active==config.localSeat and not own.folded and not own.allIn and not own.eliminated
    and runtime.pendingLocalTurn~=view.public.turnId
  if allowed and uiTurn~=view.public.turnId then
    uiTurn=view.public.turnId
    if config.role=="client" then gameTable.callValue=own.contribution+view.public.toCall end
    pcall(LogicSet,"iLastRaiseAmount",math.max(0,view.public.minimumRaise-view.public.toCall))
    pcall(HumanPlayerUI_ResetSlider);pcall(inputProxy.SetBetValueFromSlider,inputProxy,0)
    pcall(AgentSetProperty,"btn_call",kTextNode,view.public.toCall==0 and "btn_check" or "btn_call")
    pcall(ChorePlay,"ui_player_activate.chore");pcall(LogicSet,"Enable Betting UI",true)
  elseif not allowed and uiTurn then disableInput() end
end
local function originalSeatBot(player,state)
  local gameTable=player.parentTable
  player.pnmAI=player.pnmAI or PokerAI(10,5)
  local board=BoardState()
  board.numChips=player:GetChips();board.bigBlind=gameTable:GetBigBlindValue()
  board.callValue=math.max(0,gameTable:GetCallValue()-player:GetChipsInPot())
  board.potSize=gameTable:GetPotManager():GetAmount();board.minRaise=board.callValue+LogicGet("iLastRaiseAmount")
  board.mediumRaise=board.minRaise+board.bigBlind;board.bigRaise=board.minRaise+4*board.bigBlind
  board.checkFold=board.callValue==0 and 0 or -1;board.position=player:GetPosition(state)
  board.communityCards=Hand();board.communityCards:AddCommunityCards(gameTable:GetCommunityCards().cards)
  board.numPlayers=#gameTable:GetActivePlayers();board.hand=player:GetHand()
  local result
  if state.name=="ModePreFlop" then result=player.pnmAI:BetPreflop(board) else result=player.pnmAI:BetPostflop(board) end
  result=math.floor(result/100)*100
  local command={action=result<0 and "fold" or result<=board.callValue and "call" or "raise",amount=0}
  if command.action=="raise" then command.amount=math.min(board.numChips,math.max(result,board.minRaise)) end
  return adapter.applyAction(gameTable,"player",command,state)
end
local function replica(gameTable)
  if not runtime.tableReady or not view or (lastViewSequence and view.public.sequence<=lastViewSequence) then return end
  local newHand=currentHand~=view.public.handId;currentHand=view.public.handId;gameTable.handNumber=currentHand
  local startingDeal=view.public.street=="dealing" and lastReplicaStreet~="dealing"
  if newHand or startingDeal then
    lastVisualPots=0
    adapter.updateGuestPrivateHand(gameTable,config.localSeat,{})
    gameTable:ClearCommunityCards()
    for _,player in ipairs(gameTable.players) do
      player:HideHandUI(true,true);player:HideHoleCardUI(true,true);player.cHand=Hand()
    end
  end
  for _,item in ipairs(view.public.players) do
    local player=gameTable.players[seatIndices[item.seat]]
    player.chips=item.chips;player.chipsInPot=item.contribution;player.allIn=item.allIn;player.folded=item.folded
    pcall(LogicSet,"iChipcount_" .. player:GetName(),item.chips)
    pcall(AgentSetProperty,player.chipTextAgent or ("txt_chipcount_" .. player:GetName()),kText,UI_ChipsToString(item.chips))
    if newHand and not item.eliminated then
      for i=1,2 do
        if not pcall(ChorePlay,player.dealChores[i]) then error("deal_chore_failed") end
        Wait(0.17)
      end
    end
  end
  local community=CardContainer()
  for _,card in ipairs(view.public.communityCards) do community:Add(Card(card.rank,card.suit)) end
  gameTable.cCommunityCards=Hand();gameTable.cCommunityCards:AddCommunityCards(community)
  local own=gameTable.players[seatIndices[config.localSeat]];own.cHand=Hand()
  for _,card in ipairs(view.private.cards) do own.cHand:AddHoleCard(Card(card.rank,card.suit)) end
  own.cHand:AddCommunityCards(community);inputProxy.cHand=own.cHand
  if #view.private.cards==2 then own.cHand:Evaluate() end
  for seat,cards in pairs(view.public.revealedHands) do
    local player=gameTable.players[seatIndices[seat]];player.cHand=Hand()
    for _,card in ipairs(cards) do player.cHand:AddHoleCard(Card(card.rank,card.suit)) end
    player.cHand:AddCommunityCards(community)
    if #cards==2 then
      if #view.public.communityCards==5 then
        player.cHand:Evaluate();if not player.showingHandCards then player:ShowHandUI() end
      elseif not player.showingHoleCards then player:ShowHoleCardUI() end
    end
  end
  if not pcall(gameTable.RenderCards,gameTable) then error("render_cards_failed") end
  pcall(LogicSet,"iPotValue",view.public.pot)
  if not pcall(adapter.updateGuestPrivateHand,gameTable,config.localSeat,view.private.cards) then
    error("private_cards_failed")
  end
  if #view.private.cards==2 and not own.showingHoleCards then
    if not pcall(own.ShowHoleCardUI,own) then error("private_hud_failed") end
  end
  if newHand then pcall(ChorePlay,"ui_player_potActivate.chore") end
  for i=1,#view.public.communityCards do pcall(AgentHide,"obj_cardComm" .. i,false) end
  if #view.public.communityCards>=3 then for i=1,3 do pcall(AgentHide,"obj_cardPokerFlop" .. i,false) end end
  if #view.public.communityCards>=4 then pcall(AgentHide,"obj_cardPokerTurn",false) end
  if #view.public.communityCards>=5 then pcall(AgentHide,"obj_cardPokerRiver",false) end
  local events=view.public.recentActions
  if events and events~=json.null then
    for _,event in ipairs(events) do
      if event.turnId>(lastVisualTurn or 0) then
        if not pcall(adapter.playAction,gameTable.players[seatIndices[event.seat]],event) then
          error("action_animation_failed")
        end
        lastVisualTurn=event.turnId
      end
    end
  end
  for _,item in ipairs(view.public.players) do
    if view.public.handId>0 and item.eliminated then
      local player=gameTable.players[seatIndices[item.seat]]
      if not visualEliminations[item.seat] and (view.public.street=="complete" or newHand) then
        adapter.showElimination(player)
        visualEliminations[item.seat]=true
      end
      if startingDeal or (newHand and view.public.street~="complete" and view.public.street~="showdown") then
        adapter.hideEliminatedPlayer(player)
      end
    end
  end
  local winner=view.public.tournamentWinner
  if winner and winner~=json.null then LogicSet("sTournamentWinner",seatNames[winner]) end
  local potText=UI_ChipsToString(view.public.pot)
  local awards=view.public.potAwards
  if awards and awards~=json.null then
    local amounts={}
    for i,award in ipairs(awards) do
      amounts[i]="P" .. i .. " " .. UI_ChipsToString(award.amount)
      if i>lastVisualPots then
        if #award.winners>1 then ChorePlay("ui_player_splitpot.chore") end
        lastVisualPots=i
      end
    end
    if view.public.street=="complete" and #amounts>0 then potText=table.concat(amounts,"  |  ") end
  end
  pcall(AgentSetProperty,"txt_potAmount",kText,potText)
  pcall(CameraManager_SetActiveCamera)
  lastViewSequence=view.public.sequence
  lastReplicaStreet=view.public.street
end
local function startIfRequested()
  if runtime.inGame or not runtime.nativeStartPending then return end
  local request=read("start.json")
  if not request or request.sessionId~=config.sessionId then return end
  local latest=read("session-config.json")
  if latest and latest.sessionId==config.sessionId then config.controlledSeats=latest.controlledSeats end
  runtime.started=true
  -- The native Play Game callback closes its initialized menu before entering the table.
  -- Starting here races menu initialization and can leave the menu over the poker scene.
end
local function waitForGameToClose()
  -- The native round expects a valid action. Keep it suspended until the game closes.
  while true do WaitForNextFrame() end
end
local function awaitAction(player,state)
  Player.EvaluateAndAct(player,state)
  local gameTable=player.parentTable
  snapshot()
  while not endRequested() do
    local latest=read("session-config.json")
    if latest and latest.sessionId==config.sessionId then config.controlledSeats=latest.controlledSeats end
    if not config.controlledSeats[runtime.activeSeat] then
      if runtime.activeSeat=="player" then return originalSeatBot(player,state) end
      return original.aiEvaluate(player,state)
    end
    local action=read("command.json")
    local cancellation=read("command-cancel.json")
    if cancellation and cancellation.sessionId==config.sessionId and cancellation.handId==gameTable.handNumber
      and cancellation.turnId==runtime.turnId and cancellation.seat==runtime.activeSeat then
      if action and action.sequence==cancellation.sequence then
        os.remove(path("command.json"));action=nil
      elseif action and action.sequence>cancellation.sequence then
        os.remove(path("command-cancel.json"));cancellation=nil
      end
      if cancellation and (not action or action.sequence==cancellation.sequence) then os.remove(path("command-cancel.json")) end
    end
    if action and action.sessionId==config.sessionId and action.handId==gameTable.handNumber and action.turnId==runtime.turnId
      and action.seat==runtime.activeSeat and type(action.sequence)=="number" and action.sequence==math.floor(action.sequence)
      and action.sequence>runtime.lastCommand then
      runtime.lastCommand=action.sequence;os.remove(path("command.json"))
      local valid,apply=pcall(adapter.prepareAction,gameTable,runtime.activeSeat,action,state)
      local accepted,code,label=false,nil,nil
      if valid then accepted,code,label=pcall(apply) end
      local result={accepted=accepted,fatal=valid and not accepted,sessionId=config.sessionId,handId=action.handId,
        turnId=action.turnId,sequence=action.sequence,seat=action.seat,action=action.action}
      while not write("action-result.json",result) do
        if endRequested() then return waitForGameToClose() end
        WaitForNextFrame()
      end
      if accepted then return code,label end
      if result.fatal then
        return waitForGameToClose()
      end
    end
    WaitForNextFrame()
  end
  return waitForGameToClose()
end
local function createInputProxy(gameTable)
  local proxy=HumanPlayer("Player",gameTable);proxy.QueueAction=queueLocalAction
  -- Solo fast-forward must never make decisions for remote humans.
  proxy.OnButtonA=function(self,event)
    if LogicGet("Enable Betting UI") then return self:QueueAction(Player.Action.CALL) end
    if config.role=="host" and not runtime.tournamentWinner and LogicGet("bWaitingToDeal") then GameObject:OnButtonDeal() end
  end
  proxy.OnMouseLUp=function(self,button)
    return HumanPlayer.OnMouseLUp(self,button)
  end
  return proxy
end
local function install()
  runtime.installStage="protect_progress"
  progress.install()
  original.aiEvaluate=AIPlayer.EvaluateAndAct
  runtime.installStage="launch_hook"
  local launch=CelebrityPoker
  CelebrityPoker=function(...)
    if runtime.inGame or runtime.ended then return end
    runtime.nativeStartPending=true
    while not runtime.started do
      if endRequested() then return end
      WaitForNextFrame()
    end
    runtime.inGame=true
    LogicSet("bSilentBuyIn",true);GameObject.skipOpeningSequence=true
    -- Multiplayer always starts a separate tournament, regardless of a solo save.
    local result=table.pack(pcall(launch,false))
    if not result[1] then
      write("status.json",{loaded=true,installed=true,progressIsolated=true,error="native_game_start_failed",
        stage="native_game_start",sessionId=config.sessionId,role=config.role})
      return
    end
    runtime.tableReady=true
    return table.unpack(result,2,result.n)
  end
  local getPlayer=GameTable.GetPlayer
  runtime.installStage="input_proxy"
  GameTable.GetPlayer=function(self,index) if index==nil and inputProxy and inputProxy.parentTable==self then return inputProxy end;return getPlayer(self,index) end
  local initialize=GameTable.Initialize
  GameTable.Initialize=function(self,...)
    initialize(self,...);inputProxy=createInputProxy(self)
    lastViewSequence=nil;currentHand=nil;lastVisualTurn=nil;lastReplicaStreet=nil;lastVisualPots=0;visualEliminations={}
  end
  inputProxy=createInputProxy(GameObject:GetTable())
  if config.role=="host" then
    runtime.installStage="host_hooks"
    -- Leave the final multiplayer table on screen. The solo statistics menu can start another tournament.
    EndTournament=function() end
    local deal=Game.OnButtonDeal
    Game.OnButtonDeal=function(self,...)
      if not runtime.tournamentWinner then return deal(self,...) end
    end
    local resolvePot=GameTable.ResolvePot
    GameTable.ResolvePot=function(self,...)
      runtime.activeSeat=nil;runtime.street="showdown"
      return resolvePot(self,...)
    end
    local settlePot=Pot.Resolve
    Pot.Resolve=function(self,...)
      local amount,winners=settlePot(self,...)
      if runtime.street=="showdown" and amount>0 and #winners>0 then
        local seats={}
        for i,winner in ipairs(winners) do seats[i]=assert(names[winner:GetName()],"Unexpected winner") end
        potAwards[#potAwards+1]={amount=amount,winners=seats}
      end
      return amount,winners
    end
    local doRound=GameTable.DoRound
    GameTable.DoRound=function(self,...)
      recentActions,potAwards={}, {}
      handTotal=self:GetTableTotal()
      runtime.activeSeat=nil;runtime.street="dealing"
      local result={doRound(self,...)}
      local winner=GameObject:IsGameOver()
      runtime.tournamentWinner=winner and names[winner:GetName()] or nil
      runtime.activeSeat=nil;runtime.street="complete";snapshot()
      return table.unpack(result)
    end
    for _,class in ipairs({HumanPlayer,AIPlayer}) do
    local previous=class.EvaluateAndAct
    class.EvaluateAndAct=function(self,state)
      runtime.turnId=runtime.turnId+1
      runtime.activeSeat=assert(names[self:GetName()],"Unexpected player")
      runtime.street=({ModePreFlop="preflop",ModeFlop="flop",ModeTurn="turn",ModeRiver="river"})[state.name] or state.name
      snapshot()
      local before=self:GetChips();local a,b
      if config.controlledSeats[runtime.activeSeat] then a,b=awaitAction(self,state)
      elseif runtime.activeSeat=="player" then a,b=originalSeatBot(self,state)
      else a,b=previous(self,state) end
      adapter.recordAction(recentActions,runtime.activeSeat,b,a,before-self:GetChips(),runtime.turnId)
      runtime.activeSeat=nil
      return a,b
    end
  end else
    runtime.installStage="replica_hooks"
    Game.RunTournament=function() LogicSet("bInGame",true);CameraManager_SetActiveCamera();UI_HideCursor(false) end
    Game.DoRound=function() end
    Game.OnButtonDeal=function() end
  end
  GameObject.skipOpeningSequence=true
  runtime.installed=true
  runtime.installStage="runtime_loop"
  write("status.json",{loaded=true,installed=true,lua=_VERSION,sessionId=config.sessionId,role=config.role,progressIsolated=true})
  local elapsed=0
  while true do
    if endRequested() then
      finishSession()
      return
    end
    startIfRequested()
    local incoming=read("view.json")
    if incoming and incoming.public.sessionId==config.sessionId and incoming.private.seat==config.localSeat then view=incoming end
    local error=read("action-error.json")
    if error and view and error.sessionId==config.sessionId and error.turnId==view.public.turnId then runtime.pendingLocalTurn=nil;os.remove(path("action-error.json")) end
    local failed=false
    if not runtime.agentBindings then
      if guarded("bindings",function()
        if SceneIsActive("ui_player.scene") then
          if write("ui-agents.json",{agents=json.array(SceneGetAgentNames("ui_player.scene"))}) then
            runtime.agentBindings=true
          else
            error("agent_manifest_write_failed")
          end
        end
      end) then failed=true end
    end
    if config.role=="host" then
      if not guarded("snapshot",function()
        local latest=read("session-config.json");if latest and latest.sessionId==config.sessionId then config.controlledSeats=latest.controlledSeats end
        if not snapshot() then error("host_frame_write_failed") end
      end) then failed=true end
    else
      if not guarded("replica",function() replica(GameObject:GetTable()) end) then failed=true end
    end
    if not guarded("input",function() updateInput(GameObject:GetTable()) end) then failed=true end
    if not failed and runtime.snapshotFailed then
      if write("status.json",{loaded=true,installed=true,progressIsolated=true,snapshotError=false,sessionId=config.sessionId,role=config.role}) then
        runtime.snapshotFailed=false;runtime.lastReportedStage=nil;runtime.lastReportedDetail=nil
      end
    end
    repeat WaitForNextFrame();elapsed=elapsed+GetAverageFrameTime() until elapsed>=0.1
    elapsed=0
  end
end
write("status.json",{loaded=true,lua=_VERSION,sessionId=config.sessionId})
ThreadStart(function()
  while not (GameObject and HumanPlayer and AIPlayer and Player and GameObject:GetTable()
    and (config.role=="client" or (Pot and Pot.Resolve))) do
    if endRequested() then finishSession();return end
    WaitForNextFrame()
  end
  local ok=pcall(install)
  if not ok then write("status.json",{loaded=true,installed=false,error="runtime_install_failed",stage=runtime.installStage,sessionId=config.sessionId,role=config.role}) end
end)
