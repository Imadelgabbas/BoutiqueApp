import subprocess,json,base64,urllib.request as req,urllib.parse as parse,http.client,ssl,socket
def kube(*args):
    return subprocess.check_output(['sudo','k3s','kubectl','-n','monitoring',*args]).decode().strip()
ip=kube('get','service','supervision-grafana','-o','jsonpath={.spec.clusterIP}')
proto=kube('get','deploy','supervision-grafana','-o','jsonpath={.spec.template.spec.containers[?(@.name=="grafana")].env[?(@.name=="GF_SERVER_PROTOCOL")].value}')
def secret(field):
    return base64.b64decode(kube('get','secret','supervision-grafana','-o','jsonpath={.data.'+field+'}'))
auth='Basic '+base64.b64encode(secret('admin-user')+b':'+secret('admin-password')).decode()
if proto=='https':
    name='supervision-grafana.monitoring.svc'
    context=ssl.create_default_context(cadata=kube('get','cm','boutique-grafana-web-ca','-o','jsonpath={.data.tls\\.crt}'))
    class DirectTLS(http.client.HTTPSConnection):
        def connect(self):
            self.sock=context.wrap_socket(socket.create_connection((ip,80),self.timeout),server_hostname=name)
    def get(path):
        conn=DirectTLS(name,80,timeout=12,context=context)
        try:
            conn.request('GET',path,headers={'Authorization':auth})
            response=conn.getresponse()
            if response.status!=200: raise RuntimeError(f'Grafana HTTPS status {response.status}')
            return json.loads(response.read())
        finally: conn.close()
else:
    def get(path):
        return json.load(req.urlopen(req.Request('http://'+ip+path,headers={'Authorization':auth}),timeout=12))
d=get('/api/dashboards/uid/boutique-emsi')['dashboard']
print('Grafana',d['title'],len(d['panels']),'protocol',proto or 'http')
for panel in d['panels']:
    uid=panel['datasource']['uid']
    suffix='/api/v1/query?query=' if uid=='prometheus' else '/loki/api/v1/query_range?limit=1&query='
    data=get('/api/datasources/proxy/uid/'+uid+suffix+parse.quote(panel['targets'][0]['expr']))['data']
    print(panel['title'],len(data['result']))
