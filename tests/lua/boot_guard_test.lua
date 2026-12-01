local json=dofile("game/Json.lua")
local originalDofile,originalOpen=dofile,io.open
local passed=0
local function run(name,config,ended,heartbeat,blocked)
  local saves,prefs,creates=0,0,0
  local removed={}
  local savedRemove=os.remove
  os.remove=function(path) removed[path]=true end
  local savedSave,savedPrefs,savedCreate=Save,SavePrefs,Create
  Save=function() saves=saves+1 end
  SavePrefs=function() prefs=prefs+1 end
  Create=function() creates=creates+1;return true end
  io.open=function(path)
    local data=path:match("session%-config.json$") and config or path:match("end.json$") and ended
      or path:match("heartbeat.json$") and heartbeat
    if not data then return nil end
    return {read=function() return json.encode(data) end,close=function() end}
  end
  dofile=function(path)
    if path=="PNM_InstallConfig.lua" then return {directory="test"} end
    if path=="PNM_Json.lua" then return json end
    if path=="PNM_Session.lua" then return originalDofile("game/Session.lua") end
    return originalDofile(path)
  end
  local ok,err=pcall(function()
    originalDofile("game/BootGuard.lua")
    Save("persistent.prop");Save("logical:<User>\\PERSISTENT.PROP");SavePrefs()
    assert(saves==(blocked and 0 or 2) and prefs==(blocked and 0 or 1),"Unexpected solo persistence behavior")
    assert(Create("logical:<User>/persistent.prop")==not blocked)
    assert(Create("other_resource.prop") and creates==(blocked and 1 or 2))
    Save("other_resource.prop");Save({})
    assert(saves==(blocked and 2 or 4),"Unrelated resources must retain their save behavior")
    local expectedCleanup=config~=nil and not blocked
    for _,file in ipairs({"view.json","view.json.tmp","host-frame.json","host-frame.json.tmp"}) do
      assert((removed["test/" .. file]==true)==expectedCleanup,"Unexpected cleanup for " .. file)
    end
  end)
  dofile,io.open,Save,SavePrefs,Create=originalDofile,originalOpen,savedSave,savedPrefs,savedCreate
  os.remove=savedRemove
  assert(ok,name .. ": " .. tostring(err));passed=passed+1;print("PASS " .. name)
end
local active={role="host",sessionId="active"}
local heartbeat={sessionId="active",expiresAt="2099-01-01T00:00:00"}
run("active multiplayer blocks startup solo synchronization",active,nil,heartbeat,true)
run("an old end marker does not stop a new session",active,{sessionId="old"},heartbeat,true)
run("ordinary solo startup keeps native persistence",nil,nil,nil,false)
run("ended multiplayer keeps native solo persistence",active,{sessionId="active"},heartbeat,false)
run("expired multiplayer cleans private files before solo startup",active,nil,{sessionId="active",expiresAt="2000-01-01T00:00:00"},false)
run("heartbeat from another session cannot enable multiplayer",active,nil,{sessionId="old",expiresAt=heartbeat.expiresAt},false)
run("missing heartbeat cannot enable multiplayer",active,nil,nil,false)
run("malformed heartbeat cannot enable multiplayer",active,nil,{sessionId="active",expiresAt="invalid"},false)
print(passed .. " bootstrap persistence tests passed.")
