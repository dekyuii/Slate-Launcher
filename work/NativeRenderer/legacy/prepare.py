from pathlib import Path
import sys
src=Path(sys.argv[1]);out=Path(sys.argv[2]);here=Path(__file__).parent
s=(src/'Models.java').read_text('utf8')
s=s[s.index(' final Catalog cat='):s.index(' int tint(')]
for a,b in [('hrq$a','gql$a'),('htf','gry'),('axq','aug'),('Field("h")','Field("g")'),('tex,"g"','tex,"f"'),('left,top,atlas','left,top'),('"a",GpuTexture.class).invoke(t.ticker,atlas)','"a").invoke(t.ticker)')]:s=s.replace(a,b)
(out/'Models.java').write_text((here/'Models.head').read_text('utf8')+'\n'+s+'\n}',encoding='utf8')