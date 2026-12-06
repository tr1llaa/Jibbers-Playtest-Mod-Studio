"""In-memory room chat; caller authenticates against a live asset session."""
from collections import deque
import html
import time
import unicodedata

HISTORY=64
PAGE=8
MAX_TEXT=240
MAX_ID=2**53-1

class Chat:
    def __init__(self, clock=time.monotonic):
        self.clock=clock
        self.rooms={}
        self.members={}

    def _event(self, room, kind, ident, name, text=""):
        state=self.rooms[room]
        state[0]+=1
        state[1].append(dict(id=state[0],kind=kind,player=ident,name=name,text=text))

    def join(self, room, ident, name):
        if ident in self.members:return
        self.rooms.setdefault(room,[0,deque(maxlen=HISTORY)])
        self.members[ident]=dict(room=room,name=name,last=0,credit=3.0,
                                 at=self.clock(),poll=-100.0)
        self._event(room,"joined",ident,name)

    def leave(self, ident):
        member=self.members.pop(ident,None)
        if member is None:return
        room=member["room"]
        self._event(room,"left",ident,member["name"])
        if not any(m["room"]==room for m in self.members.values()):
            self.rooms.pop(room,None)

    def request(self, ident, msg):
        member=self.members.get(ident)
        if member is None:raise ValueError("chat session ended")
        room=member["room"]
        now=self.clock()
        if msg["type"]=="chat-poll":
            after=msg.get("after",0)
            if type(after) is not int or not 0<=after<=MAX_ID:
                raise ValueError("invalid chat cursor")
            if now-member["poll"]<.35:return {"type":"chat-wait"}
            member["poll"]=now
            latest,history=self.rooms[room]
            if after>latest:raise ValueError("invalid chat cursor")
            rows=[e for e in history if e["id"]>after][:PAGE]
            return dict(type="chat-events",events=rows,
                        gap=bool(history and after<history[0]["id"]-1))
        if msg["type"]!="chat-send":raise ValueError("invalid chat operation")
        seq=msg.get("message_id")
        if type(seq) is not int or not 1<=seq<=MAX_ID:
            raise ValueError("invalid chat message id")
        if seq<=member["last"]:
            return dict(type="chat-ack",message_id=seq,duplicate=True)
        if seq!=member["last"]+1:raise ValueError("invalid chat message sequence")
        text=msg.get("text")
        if not isinstance(text,str) or len(text)>MAX_TEXT:
            raise ValueError("invalid chat text")
        # Reject controls, bidi overrides, surrogates, newlines, etc.
        if any(unicodedata.category(c).startswith("C") or c in "\u2028\u2029" for c in text):
            raise ValueError("invalid chat text")
        text=text.strip()
        if not text:raise ValueError("invalid chat text")
        member["credit"]=min(3.0,member["credit"]+max(0,now-member["at"])/2)
        member["at"]=now
        if member["credit"]<1:return {"type":"chat-wait"}
        member["credit"]-=1
        member["last"]=seq
        self._event(room,"message",ident,member["name"],html.escape(text))
        return dict(type="chat-ack",message_id=seq,duplicate=False)
