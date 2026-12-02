# Draws logo.svg (full) and logo-small.svg (no sleepers, for 32 px and below): a gear ring with a railway track
# bent into a W. Run from this folder: python3 make-logo.py; then see README.md for the PNG/ICO renders.
import math,sys
RUST="#B85A1C";RUSTD="#8A4214";DARK="#1E2328";LIGHT="#EDE6D8"
def gear(cx,cy,r_out,r_in,teeth,tw=0.46):
    pts=[];step=2*math.pi/teeth
    for i in range(teeth):
        a=step*i-math.pi/2
        for frac,r in [(0,r_in),(0.5-tw/2-0.05,r_in),(0.5-tw/2+0.03,r_out),(0.5+tw/2-0.03,r_out),(0.5+tw/2+0.05,r_in)]:
            t=a+step*frac; pts.append((cx+r*math.cos(t),cy+r*math.sin(t)))
    return "M"+" L".join(f"{x:.1f},{y:.1f}" for x,y in pts)+"Z"
def chaikin(p,n=6):
    for _ in range(n):
        q=[p[0]]
        for a,b in zip(p,p[1:]):
            q+=[(0.75*a[0]+0.25*b[0],0.75*a[1]+0.25*b[1]),(0.25*a[0]+0.75*b[0],0.25*a[1]+0.75*b[1])]
        q.append(p[-1]);p=q
    return p
def tang(p,i):
    a=p[max(i-1,0)];b=p[min(i+1,len(p)-1)];return math.atan2(b[1]-a[1],b[0]-a[0])
def offset(p,d): return [(x-d*math.sin(tang(p,i)),y+d*math.cos(tang(p,i))) for i,(x,y) in enumerate(p)]
def resample(p,step):
    cum=[0]
    for a,b in zip(p,p[1:]): cum.append(cum[-1]+math.dist(a,b))
    out=[];s=step/2;i=0
    while s<cum[-1]:
        while cum[i+1]<s: i+=1
        a,b=p[i],p[i+1];f=(s-cum[i])/((cum[i+1]-cum[i]) or 1)
        out.append((a[0]+(b[0]-a[0])*f,a[1]+(b[1]-a[1])*f,math.atan2(b[1]-a[1],b[0]-a[0])));s+=step
    return out
poly=lambda pts:"M"+" L".join(f"{x:.1f},{y:.1f}" for x,y in pts)
def build(detail):
    gauge=20 if detail else 20; railw=13 if detail else 14
    out=[]
    if detail:
        for x,y,a in resample(P,34):
            out.append(f'<rect x="-27" y="-4" width="54" height="8" rx="2" fill="#5E4A3A" transform="translate({x:.1f},{y:.1f}) rotate({math.degrees(a)+90:.1f})"/>')
    for s in (-gauge,gauge):
        d=poly(offset(P,s))
        out.append(f'<path d="{d}" fill="none" stroke="#0E1012" stroke-width="{railw+5}" stroke-linejoin="round" opacity="0.8" transform="translate(2,3)"/>')
        out.append(f'<path d="{d}" fill="none" stroke="#6F767D" stroke-width="{railw}" stroke-linejoin="round"/>')
        if detail: out.append(f'<path d="{d}" fill="none" stroke="#B9C0C6" stroke-width="{railw*0.28:.1f}" stroke-linejoin="round" opacity="0.75" transform="translate(-1.5,-1.5)"/>')
    G=gear(256,256,244,204,12,0.54)
    return f'''<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512">
<defs><clipPath id="c"><circle cx="256" cy="256" r="174"/></clipPath>
<clipPath id="gc"><path d="{G}"/></clipPath>
<radialGradient id="depth" cx="256" cy="236" r="190" gradientUnits="userSpaceOnUse"><stop offset="0" stop-color="#2A3036"/><stop offset="0.7" stop-color="#1A1E22"/><stop offset="1" stop-color="#0C0E10"/></radialGradient>
<radialGradient id="glow" cx="0.5" cy="0.5" r="0.5"><stop offset="0" stop-color="#E9A35A" stop-opacity="{0.22 if detail else 0.12}"/><stop offset="1" stop-color="#E9A35A" stop-opacity="0"/></radialGradient>
<filter id="grime" x="0" y="0" width="512" height="512" filterUnits="userSpaceOnUse">
<feTurbulence type="fractalNoise" baseFrequency="{0.022 if detail else 0.02}" numOctaves="4" seed="7" result="n"/>
<feColorMatrix in="n" type="matrix" values="0 0 0 0 0.16  0 0 0 0 0.09  0 0 0 0 0.04  0 0 0 {3.2 if detail else 1.4} -1.55"/></filter>
<filter id="specks" x="0" y="0" width="512" height="512" filterUnits="userSpaceOnUse">
<feTurbulence type="turbulence" baseFrequency="0.9" numOctaves="1" seed="3" result="n"/>
<feColorMatrix in="n" type="matrix" values="0 0 0 0 0.12  0 0 0 0 0.07  0 0 0 0 0.03  0 0 0 9 -5.2"/></filter>
<radialGradient id="wear" cx="256" cy="256" r="240" gradientUnits="userSpaceOnUse">
<stop offset="0.80" stop-color="#3A1E0A" stop-opacity="0"/><stop offset="1" stop-color="#3A1E0A" stop-opacity="0.45"/></radialGradient></defs>
<path d="{G}" fill="{RUST}"/>
<g clip-path="url(#gc)"><rect width="512" height="512" fill="url(#wear)"/><rect width="512" height="512" filter="url(#grime)"/>{'<rect width="512" height="512" filter="url(#specks)" opacity="0.7"/>' if detail else ''}</g>
<circle cx="256" cy="256" r="192" fill="{RUSTD}"/>{"".join(f'<circle cx="{256+182*math.cos(math.radians(30*i+15)):.1f}" cy="{256+182*math.sin(math.radians(30*i+15)):.1f}" r="5.5" fill="#5A2C0E"/><circle cx="{256+182*math.cos(math.radians(30*i+15))-1.3:.1f}" cy="{256+182*math.sin(math.radians(30*i+15))-1.3:.1f}" r="2.4" fill="#D98A4A" opacity="0.8"/>' for i in range(12)) if detail else ''}<circle cx="256" cy="256" r="174" fill="url(#depth)"/><ellipse cx="256" cy="210" rx="120" ry="90" fill="url(#glow)"/>
<circle cx="256" cy="256" r="174" fill="none" stroke="#14171A" stroke-width="6" opacity="0.8"/>
<g clip-path="url(#c)">{"".join(out)}</g></svg>'''
def rounded(pts,RS,step=2.0):
    # polyline with every interior corner rounded by radius R (fillet), sampled densely
    out=[pts[0]]
    for i in range(1,len(pts)-1):
        p0,p1,p2=pts[i-1],pts[i],pts[i+1]; R=RS[i-1]
        v1=((p0[0]-p1[0]),(p0[1]-p1[1]));v2=((p2[0]-p1[0]),(p2[1]-p1[1]))
        l1=math.hypot(*v1);l2=math.hypot(*v2);u1=(v1[0]/l1,v1[1]/l1);u2=(v2[0]/l2,v2[1]/l2)
        ang=math.acos(max(-1,min(1,u1[0]*u2[0]+u1[1]*u2[1])))
        t=R/math.tan(ang/2)
        a=(p1[0]+u1[0]*t,p1[1]+u1[1]*t);b=(p1[0]+u2[0]*t,p1[1]+u2[1]*t)
        bis=(u1[0]+u2[0],u1[1]+u2[1]);bl=math.hypot(*bis);d=R/math.sin(ang/2)
        c=(p1[0]+bis[0]/bl*d,p1[1]+bis[1]/bl*d)
        sa=math.atan2(a[1]-c[1],a[0]-c[0]);sb=math.atan2(b[1]-c[1],b[0]-c[0])
        da=(sb-sa+math.pi)%(2*math.pi)-math.pi
        out.append(a);n=max(4,int(abs(da)*R/step))
        out+= [(c[0]+R*math.cos(sa+da*k/n),c[1]+R*math.sin(sa+da*k/n)) for k in range(1,n)]
        out.append(b)
    out.append(pts[-1])
    # densify straights
    dense=[out[0]]
    for a,b in zip(out,out[1:]):
        n=max(1,int(math.dist(a,b)/step))
        dense+=[(a[0]+(b[0]-a[0])*k/n,a[1]+(b[1]-a[1])*k/n) for k in range(1,n+1)]
    return dense
pts=[(24,-120),(170,410),(256,168),(342,410),(488,-120)];RS=[34,26,34]   # the W: corner points and bend radii
P=rounded(pts,RS)
open("logo.svg","w").write(build(True));open("logo-small.svg","w").write(build(False))
