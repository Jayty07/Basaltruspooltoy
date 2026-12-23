"""The lock printed on the limb caps -> Basaultus_PlateLock.png (multiplied with the plate's steel, so white = bare metal)"""
import math, numpy as np
try: import cairocffi as cairo
except ImportError: import cairo
S=1024; su=cairo.ImageSurface(cairo.FORMAT_ARGB32,S,S); c=cairo.Context(su); c.set_source_rgb(1,1,1); c.paint(); c.translate(S/2,S/2); c.scale(S/2,S/2); ink=(.045,.045,.05)
def rr(x,y,w,h,r): c.new_sub_path(); c.arc(x+w-r,y+r,r,-math.pi/2,0); c.arc(x+w-r,y+h-r,r,0,math.pi/2); c.arc(x+r,y+h-r,r,math.pi/2,math.pi); c.arc(x+r,y+r,r,math.pi,1.5*math.pi); c.close_path()
c.set_source_rgb(*ink)
c.set_line_width(.055); c.arc(0,0,.86,0,2*math.pi); c.stroke()                                   # ring
c.set_line_width(.018); c.arc(0,0,.785,0,2*math.pi); c.stroke()
# padlock: shackle, body, keyhole left bare
c.set_line_width(.115); c.set_line_cap(cairo.LINE_CAP_BUTT); c.move_to(-.215,-.02); c.line_to(-.215,-.24); c.arc(0,-.24,.215,math.pi,0); c.line_to(.215,-.02); c.stroke()
rr(-.38,-.07,.76,.60,.10); c.fill(); c.set_source_rgb(1,1,1); c.arc(0,.165,.088,0,2*math.pi); c.fill(); c.move_to(-.036,.19); c.line_to(.036,.19); c.line_to(.066,.385); c.line_to(-.066,.385); c.close_path(); c.fill()
a=np.frombuffer(su.get_data(),np.uint8).reshape(S,S,4)[...,:3].copy()
import cv2; cv2.imwrite('/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/Basaultus_PlateLock.png',a)
