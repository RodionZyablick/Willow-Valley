# Independent Python design comparison; does not execute the C# implementation.
from heapq import heappush, heappop
from random import Random
W,H=72,48
N=W*H
D=((1,0),(0,1),(-1,0),(0,-1))
def dist(a,b):return abs(a[0]-b[0])+abs(a[1]-b[1])
def neighbors(c,blocked):
 for dx,dy in D:
  p=(c[0]+dx,c[1]+dy)
  if 0<=p[0]<W and 0<=p[1]<H and p not in blocked:yield p
def reference(a,b,blocked):
 if a in blocked or b in blocked:return None
 if a==b:return []
 q=[(dist(a,b),0,a,0)];cost={a:0};parent={};seq=1
 while q:
  _,_,c,g=heappop(q)
  if cost[c]!=g:continue
  if c==b:
   result=[]
   while c!=a:result.append(c);c=parent[c]
   return result[::-1]
  for p in neighbors(c,blocked):
   if cost.get(p,N)<=g+1:continue
   cost[p]=g+1;parent[p]=c;heappush(q,(g+1+dist(p,b),seq,p,g+1));seq+=1
 return None
class Indexed:
 def __init__(self,blocked):
  self.cost=[0]*N;self.parent=[0]*N;self.seen=[0]*N;self.stamp=0;self.blocked=blocked
 @staticmethod
 def idx(c):return c[1]*W+c[0]
 @staticmethod
 def at(i):return (i%W,i//W)
 def find(self,a,b):
  if a in self.blocked or b in self.blocked:return None
  if a==b:return []
  self.stamp+=1;s=self.stamp;first,last=self.idx(a),self.idx(b);seq=1
  self.seen[first]=s;self.cost[first]=0;self.parent[first]=-1
  q=[(dist(a,b),0,first,0)]
  while q:
   _,_,i,g=heappop(q)
   if self.cost[i]!=g:continue
   if i==last:
    result=[None]*g
    for j in range(g-1,-1,-1):result[j]=self.at(i);i=self.parent[i]
    assert i==first
    return result
   for p in neighbors(self.at(i),self.blocked):
    n=self.idx(p)
    if self.seen[n]==s and self.cost[n]<=g+1:continue
    self.seen[n]=s;self.cost[n]=g+1;self.parent[n]=i
    heappush(q,(g+1+dist(p,b),seq,n,g+1));seq+=1
  return None
rng=Random(566);count=0
for variant in range(6):
 blocked={(x,y) for y in range(H) for x in range(W) if rng.random()<(0,.05,.15,.28,.38,.02)[variant]}
 if variant==5:blocked.update((36,y) for y in range(H))
 solver=Indexed(blocked)
 for _ in range(200):
  a=(rng.randrange(W),rng.randrange(H));b=(rng.randrange(W),rng.randrange(H))
  assert solver.find(a,b)==reference(a,b,blocked),(variant,a,b)
  count+=1
print(f'{count} exact path comparisons passed in independent Python design model (NOT C# runtime).')
