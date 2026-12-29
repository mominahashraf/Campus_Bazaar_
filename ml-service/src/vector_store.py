"""Local TF-IDF retrieval by default; retain the original FAISS implementation as an opt-in."""
import json
import os
import threading
from pathlib import Path
from types import SimpleNamespace
from sklearn.feature_extraction.text import TfidfVectorizer
from sklearn.metrics.pairwise import cosine_similarity

BASE_DIR=Path(__file__).resolve().parent.parent
ORIGINAL=BASE_DIR/'data'/'faiss_index'/'chunks_metadata.json'
LOCAL=BASE_DIR/'data'/'local_chunks.json'
LOCK=threading.RLock()
USE_FAISS=os.environ.get('CAMPUS_ML_USE_FAISS','0')=='1'

def _read():
    original=json.loads(ORIGINAL.read_text(encoding='utf-8')) if ORIGINAL.exists() else []
    local=json.loads(LOCAL.read_text(encoding='utf-8')) if LOCAL.exists() else []
    return original+local

def load_or_create_index():
    if USE_FAISS:
        from vector_store_faiss import load_or_create_index as function
        return function()
    with LOCK:
        records=_read()
    return SimpleNamespace(ntotal=len(records)), records

def add_document_chunks(chunks, filename, departments, category):
    if USE_FAISS:
        from vector_store_faiss import add_document_chunks as function
        return function(chunks,filename,departments,category)
    if isinstance(departments,str): departments=[departments]
    departments=[str(d).upper() for d in departments if d] or ['ALL']
    with LOCK:
        local=json.loads(LOCAL.read_text(encoding='utf-8')) if LOCAL.exists() else []
        # Replace previous chunks for the same file instead of duplicating them.
        local=[r for r in local if r.get('filename')!=filename]
        local.extend(dict(filename=filename,department=departments[0],departments=departments,category=category,text=c) for c in chunks)
        temp=LOCAL.with_suffix('.tmp')
        temp.write_text(json.dumps(local,ensure_ascii=False),encoding='utf-8')
        temp.replace(LOCAL)
    return len(chunks)

def search_similar_chunks(query,top_k=4,department_filter=None):
    if USE_FAISS:
        from vector_store_faiss import search_similar_chunks as function
        return function(query,top_k,department_filter)
    with LOCK: records=_read()
    if department_filter and department_filter.upper()!='ALL':
        records=[r for r in records if department_filter.upper() in [str(x).upper() for x in r.get('departments',[r.get('department','')])]]
    if not records:return []
    try:
        vec=TfidfVectorizer(stop_words='english',ngram_range=(1,2),sublinear_tf=True)
        mat=vec.fit_transform([r.get('filename','')+' '+r.get('text','') for r in records])
        scores=cosine_similarity(vec.transform([query]),mat).ravel()
    except ValueError:return []
    results=[]
    for i in scores.argsort()[::-1][:max(1,min(int(top_k),20))]:
        if scores[i]<=0:continue
        r=dict(records[int(i)])
        r['score']=round(float(scores[i]),4)
        r['departments']=r.get('departments',[r.get('department','')])
        r['department']=', '.join(r['departments'])
        results.append(r)
    return results
