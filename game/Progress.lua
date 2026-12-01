local M = {}

local indices = {
  ["Active Deck Index"] = { minimum=1, maximum=8, default=1 },
  ["Active Felt Index"] = { minimum=1, maximum=27, default=1 },
  ["Unlocks - UI Current Deck"] = { minimum=-1, maximum=6, default=0 },
  ["Unlocks - UI Current Felt"] = { minimum=-1, maximum=25, default=0 }
}

function M.install()
  local readSolo = PersistentData_Get
  local values = {
    ["Showed Tutorial"]=true, ["Save Valid"]=false, ["Unlocks - Chance of Unlock"]=0,
    bFirstUnlockItemShown=true,
    stats_allInsTotalLifetime=0, stats_allInsWonLifetime=0, stats_currentBalance=0,
    stats_handsPlayedLifetime=0, stats_handsWonLifetime=0, stats_mostMoneyLostInOneHand=0,
    stats_numFlopsSeen=0, stats_numTournamentsPlayed=0, stats_numTournamentsWon=0,
    stats_playerRank=0, stats_playersKnockedOut=0, stats_showdownsWonLifetime=0
  }
  local present = { bTournamentStarted=true }
  for key in pairs(values) do present[key]=true end

  PersistentData_Get = function(key)
    local value
    if present[key] then value=values[key] else value=readSolo(key) end
    local index = indices[key]
    if index and (type(value)~="number" or value~=math.floor(value) or value<index.minimum or value>index.maximum) then
      return index.default
    end
    return value
  end
  PersistentData_Set = function(key,value)
    present[key]=true
    values[key]=value
  end
  PersistentData_Remove = function(key)
    present[key]=true
    values[key]=nil
  end

  local function ignore() end
  for _,name in ipairs({"SavePrefs","SaveGame","PersistentData_Save","CelebrityPoker_SaveGame","AchievementManager_Unlock"}) do
    if type(_G[name])=="function" then _G[name]=ignore end
  end
  -- Keep solo item offers, unlocks and their popups out of the multiplayer tournament.
  GameTable.UpdateUnlockChance=ignore
  Game.UnlockSpecialItem=ignore

  -- The original debug output can include all players' hands.
  print=ignore
  Print=ignore
end

return M
