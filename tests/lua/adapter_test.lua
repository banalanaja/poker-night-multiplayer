-- Fake boundary objects exercise our adapter without copying game scripts.
local adapter = dofile("game/PokerNightMultiplayer.lua")
local passed = 0
local function test(name, fn)
  local ok, err = pcall(fn)
  if not ok then error(name .. ": " .. tostring(err)) end
  passed = passed + 1
  print("PASS " .. name)
end
local function rejected(fn) assert(not pcall(fn), "Expected rejection") end
local function container(cards)
  return { GetSize = function() return #cards end, Get = function(_,i)
    local c = cards[i]
    return { GetRank = function() return c[1] end, GetSuit = function() return c[2] end }
  end }
end
local names = { "Max", "Strongbad", "Heavy", "Tycho", "Player" }
local players = {}
for i, name in ipairs(names) do
  local p = { name = name, chips = 1000, contribution = 0, hole = container({{i+2,1},{i+3,2}}) }
  function p:GetName() return self.name end
  function p:GetChips() return self.chips end
  function p:GetChipsInPot() return self.contribution end
  function p:GetHand() return { holeCards = self.hole } end
  function p:IsFolded() return self.folded or false end
  function p:IsBusted() return false end
  function p:IsAllIn() return self.chips == 0 end
  players[i] = p
end
local tableObject = { cardsTurnedOver = false, callValue = 100 }
function tableObject:GetPlayers() return players end
function tableObject:GetCommunityCards() return { cards = container({}) } end
function tableObject:GetPotManager() return { GetAmount = function() return 150 end } end
function tableObject:GetCallValue() return self.callValue end
function tableObject:GetBigBlindValue() return 100 end
function LogicGet(_) return 100 end
Player = { Action = { CALL = 1, RAISE = 2, FOLD = 3 } }
function Player.Call(p) local amount = math.min(p.chips, tableObject.callValue - p.contribution); p.chips = p.chips - amount; p.contribution = p.contribution + amount end
local raiseSeen
function Player.Raise(_, amount, state) raiseSeen = amount end
test("snapshot separates public and hidden cards", function()
  local snapshot = adapter.capture(tableObject, { sessionId="test",handId=1,turnId=1,sequence=1,activeSeat="heavy",street="preflop" })
  assert(snapshot.public.players[3].seat == "heavy")
  assert(snapshot.public.players[3].holeCards == nil and next(snapshot.public.revealedHands) == nil)
  assert(#snapshot.holeCards.heavy == 2 and snapshot.holeCards.heavy[1].rank == 5)
  assert(snapshot.public.toCall == 100 and snapshot.public.minimumRaise == 200)
end)
test("partial deal does not publish an incomplete private hand", function()
  local previous=players[3].hole
  players[3].hole=container({{5,1}})
  local snapshot=adapter.capture(tableObject,{sessionId="test",handId=1,turnId=1,sequence=2,street="dealing"})
  assert(#snapshot.holeCards.heavy==0)
  assert(#snapshot.holeCards.max==0,"A complete hand from a previous frame must also stay hidden while dealing")
  players[3].hole=previous
end)

test("wire contribution converts to engine raise increment", function()
  adapter.applyAction(tableObject,"heavy",{action="raise",amount=350},{name="ModePreFlop"})
  assert(raiseSeen == 250)
end)
test("illegal actions rejected without a game mutation", function()
  rejected(function() adapter.applyAction(tableObject,"heavy",{action="check"},{name="ModePreFlop"}) end)
  rejected(function() adapter.applyAction(tableObject,"heavy",{action="raise",amount=101},{name="ModePreFlop"}) end)
  rejected(function() adapter.applyAction(tableObject,"heavy",{action="raise",amount=-1},{name="ModePreFlop"}) end)
  rejected(function() adapter.applyAction(tableObject,"heavy",{action="call",amount=1},{name="ModePreFlop"}) end)
end)
test("fold delegates mutation to round driver", function()
  local action = adapter.applyAction(tableObject,"max",{action="fold"},{name="ModePreFlop"})
  assert(action == Player.Action.FOLD and not players[1].folded)
end)
test("all-in below call uses engine call", function()
  players[3].chips = 50
  local action, text = adapter.applyAction(tableObject,"heavy",{action="allIn"},{name="ModePreFlop"})
  assert(action == Player.Action.CALL and text == "allIn" and players[3].chips == 0)
end)
test("normal showdown reveals only the players already shown by the engine", function()
  players[3].showingHandCards=true
  local hidden=adapter.capture(tableObject,{sessionId="test",handId=1,turnId=1,sequence=2,street="preflop"})
  assert(hidden.public.revealedHands.heavy==nil,"Solo spectator UI must not reveal cards in multiplayer")
  local snapshot=adapter.capture(tableObject,{sessionId="test",handId=1,turnId=1,sequence=2,street="showdown"})
  assert(#snapshot.public.revealedHands.heavy==2 and snapshot.public.revealedHands.max==nil)
  players[3].showingHandCards=false
end)

test("opponent folded cards remain hidden at showdown", function()
  tableObject.cardsTurnedOver = true
  players[1].folded = true
  local snapshot = adapter.capture(tableObject, {sessionId="test",handId=1,turnId=1,sequence=2,street="showdown"})
  assert(snapshot.public.revealedHands.max == nil and #snapshot.public.revealedHands.heavy == 2)
end)
test("engine reveal flags cannot expose hands during dealing or an active bet", function()
  tableObject.cardsTurnedOver = true
  local context = { sessionId="test", handId=2, turnId=3, sequence=3, street="dealing" }
  assert(next(adapter.capture(tableObject, context).public.revealedHands) == nil)
  context.street = "river"; context.activeSeat = "tycho"
  assert(next(adapter.capture(tableObject, context).public.revealedHands) == nil)
  context.activeSeat = nil
  assert(#adapter.capture(tableObject, context).public.revealedHands.tycho == 2)
end)
test("a guest's private card display clears between hands", function()
  local hidden, rendered = {}, {}
  function Card(rank, suit) return {rank=rank,suit=suit} end
  function CardRenderer_Render(agent, card) rendered[agent]=card end
  function AgentHide(agent, hide) hidden[agent]=hide end
  function LogicSet() end

  adapter.updateGuestPrivateHand(tableObject,"heavy",{{rank=6,suit=1},{rank=7,suit=3}})
  assert(hidden.obj_cardPokerPlayer1==false and hidden.obj_cardPokerPlayer2==false)
  adapter.updateGuestPrivateHand(tableObject,"heavy",{})
  assert(hidden.obj_cardPokerPlayer1==true and hidden.obj_cardPokerPlayer2==true)
  adapter.updateGuestPrivateHand(tableObject,"heavy",{{rank=13,suit=1},{rank=14,suit=3}})
  assert(hidden.obj_cardPokerPlayer1==false and hidden.obj_cardPokerPlayer2==false)
  assert(rendered.obj_cardPokerPlayer1.rank==13 and rendered.obj_cardPokerPlayer2.rank==14)
end)
test("the guest can restore action history without confusing bet or all-in", function()
  local history = {}
  for turn=1,65 do adapter.recordAction(history,"heavy","check",Player.Action.CALL,0,turn) end
  assert(#history==64 and history[1].turnId==2 and history[64].turnId==65)
  local result = {}
  players[3].FireActionChore=function(self,code,label) result={code,label,self.lastBetAmount} end
  adapter.recordAction(history,"heavy","bet",Player.Action.RAISE,200,66)
  adapter.recordAction(history,"heavy","allIn",Player.Action.RAISE,300,67)
  adapter.playAction(players[3],history[63])
  assert(result[1]==Player.Action.RAISE and result[2]=="bet" and result[3]==200)
  adapter.playAction(players[3],history[64])
  assert(result[1]==Player.Action.RAISE and result[2]=="allIn")
  adapter.recordAction(history,"heavy","allIn",Player.Action.CALL,100,68)
  adapter.playAction(players[3],history[64])
  assert(result[1]==Player.Action.CALL and result[2]=="allIn" and result[3]==100)
end)
test("payout does not double-count chips already credited by the engine", function()
  local context={sessionId="test",handId=2,turnId=3,sequence=3,street="showdown",handTotal=4500}
  local chips=players[5].chips
  players[5].chips=1425
  assert(adapter.capture(tableObject,context).public.pot==75)
  players[5].chips=1500
  assert(adapter.capture(tableObject,context).public.pot==0)
  players[5].chips=chips
  local won=adapter.potsWon({{amount=500,winners={"heavy","tycho"}},{amount=200,winners={"heavy"}}},"heavy")
  assert(#won==2 and won[1]==1 and won[2]==2)
end)
test("the guest marks an elimination with the native status and hides only character models", function()
  local logic,played,hidden,action = {},{},{},{}
  function LogicSet(key,value) logic[key]=value end
  function ChorePlay(name) played[#played+1]=name end
  function AgentHide(name,value,instant) hidden[name]=value and instant end
  kAction_Busted="busted"
  players[3].FireActionChore=function(_,code,label) action={code,label} end
  adapter.showElimination(players[3])
  assert(logic.bBustedHeavy and played[1]=="ui_status_heavy_fold.chore")
  assert(action[1]==0 and action[2]==kAction_Busted)
  adapter.hideEliminatedPlayer(players[3])
  adapter.hideEliminatedPlayer(players[5])
  assert(hidden.Heavy and hidden.Player==nil)
end)
print(passed .. " Lua adapter boundary tests passed; no live game validation.")
