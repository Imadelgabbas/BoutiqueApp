import subprocess,json,base64,urllib.request as req,urllib.parse as parse
def kube(*args):
 return subprocess.check_output(['sudo','k3s','kubectl','-n','monitoring',*args]).decode().strip()
g=kube('get','service','supervision-grafana','-o','jsonpath={.spec.clusterIP}')
def secret(field):return base64.b64decode(kube('get','secret','supervision-grafana','-o','jsonpath={.data.'+field+'}'))
auth='Basic '+base64.b64encode(secret('admin-user')+b':'+secret('admin-password')).decode()
def get(path):
 r=req.Request('http://'+g+path,headers={'Authorization':auth})
 return json.load(req.urlopen(r,timeout=12))
d=get('/api/dashboards/uid/boutique-emsi')['dashboard']
print('Grafana',d['title'],len(d['panels']))
for panel in d['panels']:
 uid=panel['datasource']['uid']
 suffix='/api/v1/query?query=' if uid=='prometheus' else '/loki/api/v1/query_range?limit=1&query='
 data=get('/api/datasources/proxy/uid/'+uid+suffix+parse.quote(panel['targets'][0]['expr']))['data']
 print(panel['title'],len(data['result']))

