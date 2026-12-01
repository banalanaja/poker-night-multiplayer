-- Own adapter code for the inspected Telltale Lua 5.2 API.
-- Runtime.lua calls this adapter cooperatively on the game Lua thread.
local M = {}
local names = { "Max", "Strongbad", "Heavy", "Tycho", "Player" }
local seats = { "max", "strongBad", "heavy", "tycho", "player" }
local indexBySeat = {}
local playerCardAgent = "obj_cardPokerPlayer"
for i, seat in ipairs(seats) do indexBySeat[seat] = i end

local function copyCards(container)
  local result = {}
  if not container then return result end
  for i = 1, container:GetSize() do
    local card = container:Get(i)
    result[#result + 1] = { rank = card:GetRank(), suit = card:GetSuit() }
  end
  return result
end

function M.capture(gameTable, context)
  assert(context and context.sessionId and context.handId and context.turnId and context.sequence)
  local dealt = context.street ~= "dealing" and context.street ~= "idle"
  local public = {
    sessionId = context.sessionId, handId = context.handId, turnId = context.turnId,
    sequence = context.sequence, activeSeat = context.activeSeat, street = context.street,
    pot = gameTable:GetPotManager():GetAmount(), toCall = 0, minimumRaise = 0,
    communityCards = dealt and copyCards(gameTable:GetCommunityCards().cards) or {}, players = {}, revealedHands = {}
  }
  local private, stacks = {}, 0
  local resolving = context.street == "showdown" or context.street == "complete"
  local mayReveal = dealt and not context.activeSeat
  for i, player in ipairs(gameTable:GetPlayers()) do
    local seat = assert(seats[i], "Unexpected table size")
    assert(player:GetName() == names[i], "Unexpected seat ordering")
    public.players[#public.players + 1] = {
      seat = seat, chips = player:GetChips(), contribution = player:GetChipsInPot(),
      folded = player:IsFolded(), allIn = player:IsAllIn(), eliminated = player:IsBusted()
    }
    stacks = stacks + public.players[#public.players].chips
    local holeCards=dealt and copyCards(player:GetHand().holeCards) or {}
    -- Dealing yields between cards; only publish complete hands.
    private[seat] = #holeCards==2 and holeCards or {}
    if mayReveal and (gameTable.cardsTurnedOver or resolving and (player.showingHoleCards or player.showingHandCards))
      and not player:IsFolded() and #holeCards==2 then
      public.revealedHands[seat] = holeCards
    end
    if context.activeSeat == seat then
      public.toCall = math.max(0, gameTable:GetCallValue() - player:GetChipsInPot())
      public.minimumRaise = public.toCall + math.max(gameTable:GetBigBlindValue(), LogicGet("iLastRaiseAmount") or 0)
    end
  end
  if resolving and context.handTotal then
    -- Native pots remain recorded during animations after their chips have been credited.
    public.pot = math.max(0, math.min(public.pot, context.handTotal - stacks))
  end
  -- Host-only return value. Transport must project this into PublicTableState and one PrivateHand.
  return { public = public, holeCards = private }
end

function M.recordAction(history, seat, label, code, amount, turnId)
  if not label then return end
  history[#history+1] = { seat=seat, action=label, amount=amount, turnId=turnId, raised=code==Player.Action.RAISE }
  if #history>64 then table.remove(history,1) end
end

function M.playAction(player, event)
  local code = Player.Action.CALL
  if event.action=="fold" then code=Player.Action.FOLD
  elseif event.raised or event.action=="raise" or event.action=="bet" then code=Player.Action.RAISE end
  player.lastBetAmount=event.amount
  player:FireActionChore(code,event.action)
end

function M.showElimination(player)
  local name = player:GetName()
  LogicSet("bBusted" .. name,true)
  ChorePlay("ui_status_" .. name:lower() .. "_fold.chore")
  player:FireActionChore(0,kAction_Busted)
end

function M.hideEliminatedPlayer(player)
  local name = player:GetName()
  if name~="Player" then AgentHide(name,true,true) end
end

function M.potsWon(awards, seat)
  local won = {}
  for index, award in ipairs(awards) do
    for _, winner in ipairs(award.winners) do
      if winner==seat then won[#won+1]=index end
    end
  end
  return won
end

-- Finish validation before any engine mutation, so only rejected requests can be retried.
function M.prepareAction(gameTable, seat, action, state)
  local index = assert(indexBySeat[seat], "Unknown seat")
  local player = gameTable:GetPlayers()[index]
  assert(player and player:GetName() == names[index], "Unexpected player")
  assert(not player:IsFolded() and not player:IsBusted() and not player:IsAllIn(), "Inactive player")
  local toCall = math.max(0, gameTable:GetCallValue() - player:GetChipsInPot())
  local stack = player:GetChips()
  local kind = action.action
  local amount = action.amount or 0
  assert(type(amount) == "number" and amount == math.floor(amount) and amount >= 0 and amount <= stack, "Invalid amount")
  assert(kind == "raise" or amount == 0, "Unexpected amount")
  if kind == "fold" then
    -- GameTable:DoRoundState applies Fold and updates pots after this return value.
    return function() return Player.Action.FOLD, "fold" end
  elseif kind == "check" or kind == "call" then
    assert(kind ~= "check" or toCall == 0, "Cannot check")
    return function()
      Player.Call(player)
      return Player.Action.CALL, player:GetChips() == 0 and "allIn" or toCall == 0 and "check" or "call"
    end
  elseif kind == "raise" or kind == "allIn" then
    local contribution = kind == "allIn" and stack or amount
    if contribution <= toCall then
      assert(kind == "allIn", "Raise must exceed call")
      return function()
        Player.Call(player)
        return Player.Action.CALL, "allIn"
      end
    end
    local minimum = toCall + math.max(gameTable:GetBigBlindValue(), LogicGet("iLastRaiseAmount") or 0)
    assert(contribution >= minimum or contribution == stack, "Raise below minimum")
    -- Wire amount means chips paid now; the engine accepts the increment over its call value.
    return function()
      Player.Raise(player, contribution - toCall, state)
      return Player.Action.RAISE, player:GetChips() == 0 and "allIn" or toCall == 0 and state.name ~= "ModePreFlop" and "bet" or "raise"
    end
  end
  error("Unknown action")
end

function M.applyAction(gameTable, seat, action, state)
  return M.prepareAction(gameTable, seat, action, state)()
end

function M.renderPrivateHand(gameTable, seat, hand)
  local localPlayer = gameTable:GetPlayers()[assert(indexBySeat[seat], "Unknown seat")]
  assert(#hand == 2, "A private hand needs two cards")
  -- Render only the local hand on the traditional camera's player card agents.
  for i, card in ipairs(hand) do
    assert(card.rank >= 2 and card.rank <= 14 and card.suit >= 1 and card.suit <= 4, "Invalid card")
    CardRenderer_Render(playerCardAgent .. i, Card(card.rank, card.suit))
  end
  LogicSet("sMP_LocalCharacter", localPlayer:GetName())
end

function M.updateGuestPrivateHand(gameTable, seat, hand)
  local visible = #hand == 2
  if visible then M.renderPrivateHand(gameTable, seat, hand) end
  for i = 1, 2 do AgentHide(playerCardAgent .. i, not visible) end
end

function M.describeSeats()
  local result = {}
  for i, name in ipairs(names) do result[i] = { seat = seats[i], gameName = name } end
  return result
end

return M
