"""Immutable join-time playtest outfit manifest. Identifiers only, never URLs or paths."""
import json, re, math
ID=re.compile(r'(?:[A-Za-z0-9 _.-]{1,48}|(?:Mod|Cloth)/[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12})')
def unique(pairs):
    result={}
    for k,v in pairs:
        if k in result:raise ValueError('duplicate outfit key')
        result[k]=v
    return result
def outfit(raw):
    if raw is None:return None
    if not isinstance(raw,str) or len(raw.encode('utf-8'))>3072:raise ValueError('invalid outfit length')
    obj=json.loads(raw,object_pairs_hook=unique)
    if not isinstance(obj,dict) or set(obj)!= {'v','items','mods'} or type(obj['v']) is not int or obj['v']!=1:raise ValueError('invalid outfit schema')
    items,mods=obj['items'],obj['mods']
    if not isinstance(items,list) or not 1<=len(items)<=24 or not isinstance(mods,list) or len(mods)>48:raise ValueError('invalid outfit counts')
    if any(type(n) is not int or not 1<=n<=2147483647 for n in mods) or len(set(mods))!=len(mods):raise ValueError('invalid mod ids')
    seen=set()
    for i in items:
        if not isinstance(i,dict) or set(i)!= {'gear','setup','skin','hue','bag'}:raise ValueError('invalid outfit item')
        for k in ('gear','setup','skin'):
            s=i[k]
            if not isinstance(s,str) or (not ID.fullmatch(s) and not(k!='gear' and s=='')) or s in ('.','..'):raise ValueError('invalid gear identifier')
        if i['gear'] in seen:raise ValueError('duplicate outfit gear')
        seen.add(i['gear'])
        if any(type(i[k]) not in (float,int) or not math.isfinite(i[k]) or not 0<=i[k]<=1 for k in ('hue','bag')):raise ValueError('invalid outfit settings')
    return json.dumps(obj,separators=(',',':'),allow_nan=False)
def cloth_look(raw):
    if raw is None:return None
    if not isinstance(raw,str) or len(raw)>133:raise ValueError('invalid native cloth look')
    seen=set()
    for row in raw.split(';'):
        m=re.fullmatch(r'([01]):([a-f0-9]{64})',row)
        if not m or m[1] in seen:raise ValueError('invalid native cloth look')
        seen.add(m[1])
    return raw
