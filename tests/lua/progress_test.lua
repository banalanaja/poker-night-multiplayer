local progress = dofile("game/Progress.lua")
local output = print
local solo = {
  ["Active Felt Index"]=4, ["Unlocks - UI Current Deck"]=-1, ["Unlocks - UI Current Felt"]=28,
  ["Showed Tutorial"]=false, ["Save Valid"]=true, bTournamentStarted=true, ["Solo option"]=false,
  ["Unlocks - Chance of Unlock"]=1, bFirstUnlockItemShown=false, stats_numTournamentsWon=12
}
local function unexpected() error("Multiplayer reached a solo side effect") end
PersistentData_Get=function(key) return solo[key] end
PersistentData_Set=unexpected
PersistentData_Remove=unexpected
PersistentData_Save=unexpected
SavePrefs=unexpected
SaveGame=unexpected
CelebrityPoker_SaveGame=unexpected
AchievementManager_Unlock=unexpected
GameTable={ UpdateUnlockChance=unexpected }
Game={ UnlockSpecialItem=unexpected }
print=unexpected
Print=unexpected

progress.install()
assert(PersistentData_Get("Active Deck Index")==1 and solo["Active Deck Index"]==nil)
assert(PersistentData_Get("Active Felt Index")==4)
assert(PersistentData_Get("Unlocks - UI Current Deck")==-1)
assert(PersistentData_Get("Unlocks - UI Current Felt")==0)
PersistentData_Set("Active Deck Index", 2.5, true)
assert(PersistentData_Get("Active Deck Index")==1)
PersistentData_Set("Active Deck Index", 8, true)
assert(PersistentData_Get("Active Deck Index")==8 and solo["Active Deck Index"]==nil)
PersistentData_Remove("Active Deck Index", true)
assert(PersistentData_Get("Active Deck Index")==1)
output("PASS missing or invalid deck and felt preferences use session defaults")

assert(PersistentData_Get("Save Valid")==false and solo["Save Valid"]==true)
assert(PersistentData_Get("bTournamentStarted")==nil and solo.bTournamentStarted==true)
assert(PersistentData_Get("Showed Tutorial")==true and solo["Showed Tutorial"]==false)
assert(PersistentData_Get("stats_numTournamentsPlayed")==0 and solo.stats_numTournamentsPlayed==nil)
assert(PersistentData_Get("stats_numTournamentsWon")==0 and solo.stats_numTournamentsWon==12)
PersistentData_Set("stats_numTournamentsWon",1,true)
assert(PersistentData_Get("stats_numTournamentsWon")==1 and solo.stats_numTournamentsWon==12)
assert(PersistentData_Get("Solo option")==false)
PersistentData_Set("Solo option", true, true)
assert(PersistentData_Get("Solo option")==true and solo["Solo option"]==false)
PersistentData_Remove("Solo option", true)
assert(PersistentData_Get("Solo option")==nil and solo["Solo option"]==false)
output("PASS a fresh tournament uses an isolated progress overlay")

assert(PersistentData_Get("Unlocks - Chance of Unlock")==0 and solo["Unlocks - Chance of Unlock"]==1)
assert(PersistentData_Get("bFirstUnlockItemShown")==true and solo.bFirstUnlockItemShown==false)
GameTable:UpdateUnlockChance(true, true)
Game:UnlockSpecialItem("Heavy", true)
output("PASS multiplayer skips solo item offers, progression and unlocks")

PersistentData_Save(); SavePrefs(); SaveGame(); CelebrityPoker_SaveGame()
AchievementManager_Unlock("test")
print("private debug output"); Print("private debug output")
output("PASS save, achievement and debug callbacks stay disabled")
