local M = {}

function M.isActive(sessionId, read)
  local ended=read("end.json")
  if type(ended)=="table" and ended.sessionId==sessionId then return false end
  local heartbeat=read("heartbeat.json")
  -- Compare UTC strings so Lua builds with single-precision numbers keep second precision.
  return type(heartbeat)=="table" and heartbeat.sessionId==sessionId
    and type(heartbeat.expiresAt)=="string"
    and heartbeat.expiresAt:match("^%d%d%d%d%-%d%d%-%d%dT%d%d:%d%d:%d%d$")
    and heartbeat.expiresAt>os.date("!%Y-%m-%dT%H:%M:%S")
end

function M.clearPrivateFiles(directory)
  for _,name in ipairs({"host-frame.json","host-frame.json.tmp","view.json","view.json.tmp","command-cancel.json"}) do
    os.remove(directory .. "/" .. name)
  end
end

return M
