"""Read the installed StarterKit schema from an Umbraco SQLite database (read-only) into $QA_WORK:
schema-dump.json (element types, properties, compositions), datatype-options.txt (option lists) and
blocklists.json (Block List -> item element types). Use a fresh install for the cleanest result."""
import json, os, sqlite3, sys

WORK = os.environ.get("QA_WORK", ".qa-work")
os.makedirs(WORK, exist_ok=True)
db = sqlite3.connect(f"file:{sys.argv[1]}?mode=ro", uri=True)
db.row_factory = sqlite3.Row

types = {}
for r in db.execute("select n.id, lower(n.uniqueId) k, n.text name, ct.alias, ct.isElement, ct.description "
                    "from cmsContentType ct join umbracoNode n on n.id = ct.nodeId"):
    types[r["id"]] = dict(key=r["k"], name=r["name"], alias=r["alias"], element=r["isElement"], desc=r["description"], props=[])
for r in db.execute("""select pt.contentTypeId cid, pt.alias, pt.Name name, pt.Description d, pg.text grp, dn.text dt,
                        d.propertyEditorAlias ed, d.propertyEditorUiAlias ui, d.config cfg
                       from cmsPropertyType pt left join cmsPropertyTypeGroup pg on pg.id = pt.propertyTypeGroupId
                       join umbracoNode dn on dn.id = pt.dataTypeId join umbracoDataType d on d.nodeId = pt.dataTypeId
                       order by pg.sortOrder, pt.sortOrder"""):
    if r["cid"] in types:
        types[r["cid"]]["props"].append(dict(alias=r["alias"], name=r["name"], desc=r["d"], group=r["grp"], dt=r["dt"],
                                             ed=r["ed"], ui=r["ui"], cfg=r["cfg"]))
comp = [(r[0], r[1]) for r in db.execute("select parentContentTypeId, childContentTypeId from cmsContentType2ContentType")]
json.dump(dict(types=types, comp=comp), open(f"{WORK}/schema-dump.json", "w"), indent=0, default=str)

with open(f"{WORK}/datatype-options.txt", "w") as out:
    for name, ui, cfg in db.execute("select n.text, d.propertyEditorUiAlias, d.config from umbracoNode n "
                                    "join umbracoDataType d on d.nodeId = n.id where n.text like 'UMBFY%' order by 1"):
        try:
            j = json.loads(cfg or "{}")
        except ValueError:
            continue
        if isinstance(j, dict) and isinstance(j.get("items"), (list, str)):
            items = j["items"] if isinstance(j["items"], str) else [
                (x.get("value") if isinstance(x, dict) else str(x)) for x in j["items"]]
            out.write(f"{name} [{(ui or '').split('.')[-1]}]: {json.dumps({'items': items})}\n")

aliases = {k.lower(): a for k, a in db.execute("select n.uniqueId, ct.alias from cmsContentType ct join umbracoNode n on n.id = ct.nodeId")}
lists = {}
for name, cfg in db.execute("select n.text, d.config from umbracoNode n join umbracoDataType d on d.nodeId = n.id "
                            "where d.propertyEditorAlias = 'Umbraco.BlockList'"):
    blocks = json.loads(cfg).get("blocks", [])
    lists[name] = [(aliases.get((b.get("contentElementTypeKey") or "").lower()),
                    aliases.get((b.get("settingsElementTypeKey") or "").lower())) for b in blocks]
json.dump(lists, open(f"{WORK}/blocklists.json", "w"), indent=1)
print(f"{len(types)} content types, {len(lists)} block lists -> {WORK}")
